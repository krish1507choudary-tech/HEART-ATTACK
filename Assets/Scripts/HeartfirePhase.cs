using System.Collections;
using TMPro;
using UnityEngine;

/// <summary>Automatic movement and aiming; the player's only action is firing.</summary>
public class HeartfirePhase : MonoBehaviour
{
    [Header("Saved Scene Objects")]
    public Transform heart;
    public HeartHitEffect heartHealth;
    public HeartMouseControl mouseMovement;
    public Transform homePoint;
    [Tooltip("Automatic route, starting with Top, then Right, Bottom and Left.")]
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

    [Header("Automatic Movement")]
    [Min(0.1f)] public float moveSpeed = 2.6f;
    [Min(0.1f)] public float entranceDuration = 0.6f;
    [Min(1f)] public float aimSpeed = 540f;

    [Header("Shooting - Hold Space or Left Mouse")]
    [Min(0.05f)] public float shotInterval = 0.18f;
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
    private int routeIndex;
    private int defeated;
    private float remaining;
    private float fireTimer;
    private float flashTimer;
    private float damageTimer;
    private Vector3 gunRestPosition;
    private bool combatStarted;

    private void Awake()
    {
        if (arena != null) arena.SetActive(false);
        if (instructions != null) instructions.SetActive(false);
    }

    public IEnumerator Play()
    {
        if (!Configured())
        {
            Debug.LogError("Heartfire: assign the saved heart, route, gun, enemies and bullet pools.", this);
            yield break;
        }
        if (mouseMovement != null) mouseMovement.enabled = false;
        IsRunning = true;
        combatStarted = false;
        remaining = duration;
        defeated = 0;
        routeIndex = 0;
        fireTimer = 0f;
        flashTimer = 0f;
        damageTimer = 0f;
        gunRestPosition = gunSprite.transform.localPosition;
        arena.SetActive(true);
        if (instructions != null) instructions.SetActive(true);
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
            boundsMin == null || boundsMax == null || route == null || route.Length < 4 ||
            enemies == null || enemies.Length == 0 || playerBullets == null || playerBullets.Length == 0 ||
            enemyBullets == null || enemyBullets.Length == 0) return false;
        foreach (Transform point in route) if (point == null) return false;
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
        fireTimer = Mathf.Max(0f, fireTimer - dt);
        flashTimer = Mathf.Max(0f, flashTimer - dt);

        Vector3 destination = route[routeIndex].position;
        heart.position = Vector3.MoveTowards(heart.position, destination, moveSpeed * dt);
        if ((heart.position - destination).sqrMagnitude < 0.0001f)
            routeIndex = (routeIndex + 1) % route.Length;
        PositionGun(true);

        // No mouse-position or movement-key input controls this phase.
        if ((Input.GetKey(KeyCode.Space) || Input.GetMouseButton(0)) && fireTimer <= 0f)
            FirePlayerBullet();
        muzzleFlash.enabled = flashTimer > 0f;
        gunSprite.transform.localPosition = gunRestPosition - Vector3.right *
            (recoilDistance * Mathf.Clamp01(flashTimer / muzzleFlashDuration));
    }

    private void PositionGun(bool smooth)
    {
        gunPivot.position = heart.position;
        HeartfireEnemy target = NearestEnemy();
        Vector2 direction = target != null
            ? (Vector2)(target.transform.position - heart.position)
            : (Vector2)(route[routeIndex].position - heart.position);
        if (direction.sqrMagnitude < 0.0001f) direction = Vector2.up;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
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
            fireTimer = shotInterval;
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
        if (homePoint == null || route == null || route.Length == 0) return;
        Gizmos.color = new Color(1f, 0.5f, 0.76f, 0.8f);
        Vector3 previous = homePoint.position;
        foreach (Transform point in route)
        {
            if (point == null) continue;
            Gizmos.DrawLine(previous, point.position);
            Gizmos.DrawWireSphere(point.position, 0.12f);
            previous = point.position;
        }
        if (route[0] != null) Gizmos.DrawLine(previous, route[0].position);
        if (boundsMin != null && boundsMax != null)
        {
            Gizmos.color = new Color(0.7f, 1f, 0.9f, 0.4f);
            Gizmos.DrawWireCube((boundsMin.position + boundsMax.position) * 0.5f,
                boundsMax.position - boundsMin.position);
        }
    }
}
