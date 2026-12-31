using System.Collections;
using TMPro;
using UnityEngine;

using UnityEngine.InputSystem;

internal static class HeartShotInput
{
    public static bool Pressed => (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
                                  (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame);
}

/// <summary>Mouse-controlled heart movement with automatic gun rotation and aiming.</summary>
public class HeartfirePhase : MonoBehaviour
{
    [Header("Saved Scene Objects")]
    public Transform heart;
    public HeartHitEffect heartHealth;
    public HeartMouseControl mouseMovement;
    public Transform homePoint;
    [Tooltip("Legacy route markers; no longer used to move the heart.")]
    public Transform[] route;
    public GameObject arena;
    public GameObject instructions;
    public TMP_Text timerText;
    public Transform gunPivot;
    public Transform muzzle;
    public SpriteRenderer gunSprite;
    public SpriteRenderer muzzleFlash;
    public Transform boundsMin;
    public Transform boundsMax;
    public HeartfireEnemy[] enemies;
    public HeartfireProjectile[] playerBullets;
    public HeartfireProjectile[] enemyBullets;

    [Header("Player Movement and Automatic Gun")]
    [Min(0.1f)] public float moveSpeed = 8f;
    [Min(0f)] public float movementPadding = 0.5f;
    [Min(0.1f)] public float entranceDuration = 0.6f;
    [Min(1f)] public float aimSpeed = 540f;
    public float idleGunRotationSpeed = 90f;

    [Header("Shooting - Click, Z or Space")]
    [Min(0f)] public float recoilDistance = 0.06f;
    [Min(0.01f)] public float muzzleFlashDuration = 0.055f;

    [Header("Encounter")]
    [Min(3f)] public float duration = 18f;
    [Min(0.5f)] public float spawnInterval = 1.25f;
    [Min(0f)] public float hitGracePeriod = 0.75f;
    [Min(0)] public int enemyPoints = 20;
    [Min(0)] public int interceptedShotPoints = 5;

    public bool IsRunning { get; private set; }
    public Rect PlayBounds => Rect.MinMaxRect(boundsMin.position.x, boundsMin.position.y,
        boundsMax.position.x, boundsMax.position.y);

    private HeartTrail trail;
    private Camera gameplayCamera;
    private int defeated;
    private float remaining;
    private float flashTimer;
    private float damageTimer;
    private Vector3 gunRestPosition;
    private bool combatStarted;

    private void Awake()
    {
        gameplayCamera = Camera.main;
        if (arena != null) arena.SetActive(false);
        if (instructions != null) instructions.SetActive(false);
    }

    public IEnumerator Play()
    {
        if (!Configured())
        {
            Debug.LogError("Heartfire: assign the saved heart, bounds, gun, enemies and bullet pools.", this);
            yield break;
        }
        if (mouseMovement != null) mouseMovement.enabled = false;
        IsRunning = true;
        combatStarted = false;
        remaining = duration;
        defeated = 0;
        flashTimer = 0f;
        damageTimer = 0f;
        gunRestPosition = gunSprite.transform.localPosition;
        arena.SetActive(true);
        if (instructions != null)
        {
            var hint = instructions.transform.Find("Fire Instructions");
            if (hint && hint.TryGetComponent<TMP_Text>(out var label))
                label.text = "MOUSE TO MOVE - CLICK / Z / SPACE TO FIRE";
            instructions.SetActive(true);
        }
        foreach (HeartfireEnemy enemy in enemies) enemy.Retire();
        ClearBullets();
        muzzleFlash.enabled = false;
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) trail.Emitting = true;
        Cursor.visible = false;
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);

        Vector3 start = heart.position;
        float entrance = 0f;
        while (entrance < entranceDuration && Alive())
        {
            entrance += Time.deltaTime;
            heart.position = Vector3.Lerp(start, homePoint.position,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(entrance / entranceDuration)));
            PositionGun(false);
            UpdateTimer();
            yield return null;
        }
        combatStarted = true;
        float spawnTimer = 0.9f;
        while (remaining > 0f && Alive())
        {
            float dt = Time.deltaTime;
            remaining = Mathf.Max(0f, remaining - dt);
            spawnTimer -= dt;
            if (spawnTimer <= 0f)
            {
                SpawnEnemy();
                spawnTimer = spawnInterval;
            }
            UpdateTimer();
            yield return null;
        }
        Finish();
    }

    private bool Configured()
    {
        if (heart == null || heartHealth == null || homePoint == null || arena == null ||
            gunPivot == null || muzzle == null || gunSprite == null || muzzleFlash == null ||
            boundsMin == null || boundsMax == null || gameplayCamera == null ||
            enemies == null || enemies.Length == 0 || playerBullets == null || playerBullets.Length == 0 ||
            enemyBullets == null || enemyBullets.Length == 0) return false;
        foreach (HeartfireEnemy enemy in enemies) if (enemy == null) return false;
        foreach (HeartfireProjectile bullet in playerBullets) if (bullet == null) return false;
        foreach (HeartfireProjectile bullet in enemyBullets) if (bullet == null) return false;
        return true;
    }

    private void Update()
    {
        if (!IsRunning || !combatStarted || !Alive() || Time.timeScale == 0f) return;
        float dt = Time.deltaTime;
        damageTimer = Mathf.Max(0f, damageTimer - dt);
        flashTimer = Mathf.Max(0f, flashTimer - dt);

        Vector3 pointer = gameplayCamera.ScreenToWorldPoint(new Vector3(Input.mousePosition.x,
            Input.mousePosition.y, gameplayCamera.WorldToScreenPoint(heart.position).z));
        Rect area = PlayBounds;
        float padding = Mathf.Min(movementPadding, Mathf.Min(area.width, area.height) * 0.45f);
        pointer.x = Mathf.Clamp(pointer.x, area.xMin + padding, area.xMax - padding);
        pointer.y = Mathf.Clamp(pointer.y, area.yMin + padding, area.yMax - padding);
        pointer.z = heart.position.z;
        heart.position = Vector3.Lerp(heart.position, pointer, 1f - Mathf.Exp(-moveSpeed * dt));
        PositionGun(true);

        // Movement does not aim the gun; it keeps tracking enemies automatically.
        if (HeartShotInput.Pressed || Input.GetKeyDown(KeyCode.Space))
            FirePlayerBullet();
        muzzleFlash.enabled = flashTimer > 0f;
        gunSprite.transform.localPosition = gunRestPosition - Vector3.right *
            (recoilDistance * Mathf.Clamp01(flashTimer / muzzleFlashDuration));
    }

    private void PositionGun(bool smooth)
    {
        gunPivot.position = heart.position;
        HeartfireEnemy target = NearestEnemy();
        float angle;
        if (target != null)
        {
            Vector2 direction = target.transform.position - heart.position;
            if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
            angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        }
        else angle = smooth ? gunPivot.eulerAngles.z + idleGunRotationSpeed * Time.deltaTime : 90f;
        float rotation = smooth ? Mathf.MoveTowardsAngle(gunPivot.eulerAngles.z, angle,
            aimSpeed * Time.deltaTime) : angle;
        gunPivot.rotation = Quaternion.Euler(0f, 0f, rotation);
    }

    private HeartfireEnemy NearestEnemy()
    {
        HeartfireEnemy nearest = null;
        float distance = float.PositiveInfinity;
        foreach (HeartfireEnemy enemy in enemies)
        {
            if (!enemy.IsAlive) continue;
            float d = (enemy.transform.position - heart.position).sqrMagnitude;
            if (d < distance) { distance = d; nearest = enemy; }
        }
        return nearest;
    }

    private void SpawnEnemy()
    {
        int first = Random.Range(0, enemies.Length);
        for (int i = 0; i < enemies.Length; i++)
        {
            HeartfireEnemy enemy = enemies[(first + i) % enemies.Length];
            if (enemy.IsAlive) continue;
            enemy.Activate(this);
            PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
            break;
        }
    }

    private void FirePlayerBullet()
    {
        foreach (HeartfireProjectile bullet in playerBullets)
        {
            if (bullet.IsFlying) continue;
            bullet.Launch(this, muzzle.position, gunPivot.right, true);
            flashTimer = muzzleFlashDuration;
            PrototypeAudio.Play(PrototypeAudio.Cue.Block);
            break;
        }
    }

    public void FireEnemyBullet(Vector3 origin)
    {
        if (!IsRunning || !Alive()) return;
        foreach (HeartfireProjectile bullet in enemyBullets)
        {
            if (bullet.IsFlying) continue;
            Vector2 direction = ((Vector2)heart.position - (Vector2)origin).normalized;
            bullet.Launch(this, origin, direction, false);
            PrototypeAudio.Play(PrototypeAudio.Cue.Beam);
            break;
        }
    }

    public void EnemyDefeated()
    {
        if (!IsRunning || !Alive()) return;
        defeated++;
        Award(enemyPoints);
        PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
    }

    public void InterceptedShot()
    {
        if (!IsRunning || !Alive()) return;
        Award(interceptedShotPoints);
        PrototypeAudio.Play(PrototypeAudio.Cue.Shield);
    }

    private static void Award(int points)
    {
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(points);
    }

    public void HitHeart()
    {
        if (!IsRunning || !Alive() || damageTimer > 0f) return;
        damageTimer = hitGracePeriod;
        heartHealth.PlayHitEffect();
    }

    private void UpdateTimer()
    {
        if (timerText != null)
            timerText.text = remaining.ToString("0.0") + "s  /  " + defeated + " BLACK HEARTS CLEARED";
    }

    private bool Alive() { return heartHealth != null && heartHealth.RemainingLives > 0; }

    private void ClearBullets()
    {
        if (playerBullets != null)
            foreach (HeartfireProjectile bullet in playerBullets) if (bullet != null) bullet.Retire();
        if (enemyBullets != null)
            foreach (HeartfireProjectile bullet in enemyBullets) if (bullet != null) bullet.Retire();
    }

    private void Finish()
    {
        IsRunning = false;
        combatStarted = false;
        ClearBullets();
        if (enemies != null)
            foreach (HeartfireEnemy enemy in enemies) if (enemy != null) enemy.Retire();
        if (muzzleFlash != null) muzzleFlash.enabled = false;
        if (gunSprite != null && gunRestPosition != Vector3.zero)
            gunSprite.transform.localPosition = gunRestPosition;
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (arena != null) arena.SetActive(false);
        if (instructions != null) instructions.SetActive(false);
    }

    private void OnDisable() { Finish(); }

    private void OnDrawGizmosSelected()
    {
        if (boundsMin != null && boundsMax != null)
        {
            Gizmos.color = new Color(0.7f, 1f, 0.9f, 0.4f);
            Gizmos.DrawWireCube((boundsMin.position + boundsMax.position) * 0.5f,
                boundsMax.position - boundsMin.position);
        }
    }
}
