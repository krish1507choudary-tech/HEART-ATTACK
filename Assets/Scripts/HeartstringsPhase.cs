using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>A scene-authored, vertical-only dodging phase after the beam sequence.</summary>
public class HeartstringsPhase : MonoBehaviour
{
    [Header("Scene References")]
    public Transform heart;
    public HeartHitEffect heartHealth;
    public GameObject arena;
    public GameObject instructions;
    public TMP_Text timerText;
    [Tooltip("Place these lane objects by hand, ordered from bottom to top.")]
    public Transform[] lanes;
    public SpriteRenderer[] leftSignals;
    public SpriteRenderer[] rightSignals;
    [Tooltip("Projectiles are already saved under Projectile Pool in the Hierarchy.")]
    public HeartstringsProjectile[] projectiles;

    [Header("Timing")]
    [Min(3f)] public float duration = 12f;
    [Min(0.2f)] public float spawnInterval = 0.5f;
    [Min(0.2f)] public float minimumSpawnInterval = 0.38f;
    [Min(0.2f)] public float warningDuration = 0.38f;
    [Min(0.1f)] public float entranceDuration = 0.6f;
    [Tooltip("Chance of warning the heart's current lane, encouraging active dodging.")]
    [Range(0f, 1f)] public float aimedPulseChance = 0.75f;

    [Header("Movement and Scoring")]
    [Min(1f)] public float heartMoveSpeed = 10f;
    [Min(0f)] public float hitGracePeriod = 0.65f;
    [Min(0)] public int dodgePoints = 10;
    [Tooltip("Lane and signal positions define the arena; no camera-sized objects are generated.")]
    public Color idleSignalColor = new Color(1f, 0.45f, 0.72f, 0.2f);

    public bool IsRunning { get; private set; }
    public float RemainingTime { get; private set; }

    private sealed class PendingPulse
    {
        public int lane;
        public bool fromLeft;
        public float time;
    }

    private readonly List<PendingPulse> pending = new List<PendingPulse>();
    private Camera gameplayCamera;
    private HeartTrail trail;
    private int targetLane;
    private int lastLane = -1;
    private int launchCount;
    private int dodged;
    private float centerX;
    private float previousMouseY;
    private float damageCooldown;
    private bool acceptingInput;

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
            Debug.LogError("Heartstrings: assign the heart, seven lanes, signals, and projectile pool.", this);
            yield break;
        }

        IsRunning = true;
        HideCursor();
        acceptingInput = false;
        RemainingTime = duration;
        pending.Clear();
        launchCount = 0;
        dodged = 0;
        lastLane = -1;
        damageCooldown = 0f;
        centerX = lanes[lanes.Length / 2].position.x;
        targetLane = NearestLane(heart.position.y);
        previousMouseY = Input.mousePosition.y;
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) trail.Emitting = true;
        arena.SetActive(true);
        if (instructions != null) instructions.SetActive(true);
        foreach (HeartstringsProjectile projectile in projectiles) projectile.Retire();
        ResetSignals();
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);

        Vector3 start = heart.position;
        Vector3 destination = new Vector3(centerX, lanes[targetLane].position.y, start.z);
        float entrance = 0f;
        while (entrance < entranceDuration && Alive())
        {
            entrance += Time.deltaTime;
            heart.position = Vector3.Lerp(start, destination,
                Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(entrance / entranceDuration)));
            UpdateTimer();
            yield return null;
        }
        acceptingInput = true;
        float elapsed = 0f;
        float spawnTimer = 0.7f;
        while (Alive() && (elapsed < duration || pending.Count > 0 || ActiveCount() > 0))
        {
            float dt = Time.deltaTime;
            elapsed += dt;
            RemainingTime = Mathf.Max(0f, duration - elapsed);
            spawnTimer -= dt;
            if (elapsed < duration && spawnTimer <= 0f)
            {
                QueuePulse();
                spawnTimer = Mathf.Lerp(spawnInterval, Mathf.Min(spawnInterval, minimumSpawnInterval),
                    Mathf.Clamp01(elapsed / duration));
            }
            TickSignals(dt);
            UpdateTimer();
            yield return null;
        }
        Finish();
    }

    private bool Configured()
    {
        if (heart == null || heartHealth == null || arena == null || lanes == null ||
            lanes.Length < 2 || projectiles == null || projectiles.Length == 0 ||
            leftSignals == null || rightSignals == null ||
            leftSignals.Length != lanes.Length || rightSignals.Length != lanes.Length) return false;
        for (int i = 0; i < lanes.Length; i++)
            if (lanes[i] == null || leftSignals[i] == null || rightSignals[i] == null) return false;
        foreach (HeartstringsProjectile projectile in projectiles)
            if (projectile == null) return false;
        return true;
    }

    private void Update()
    {
        if (!IsRunning || !Alive() || Time.timeScale == 0f) return;
        damageCooldown = Mathf.Max(0f, damageCooldown - Time.deltaTime);
        if (!acceptingInput) return;

        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            targetLane = Mathf.Min(lanes.Length - 1, targetLane + 1);
        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            targetLane = Mathf.Max(0, targetLane - 1);

        // Keyboard selections remain in effect until the mouse actually moves.
        float mouseY = Input.mousePosition.y;
        if (Mathf.Abs(mouseY - previousMouseY) > 2f && gameplayCamera != null)
        {
            float depth = gameplayCamera.WorldToScreenPoint(heart.position).z;
            Vector3 mouse = gameplayCamera.ScreenToWorldPoint(
                new Vector3(Input.mousePosition.x, mouseY, depth));
            targetLane = NearestLane(mouse.y);
            previousMouseY = mouseY;
        }
        Vector3 position = heart.position;
        position.x = centerX;
        position.y = Mathf.MoveTowards(position.y, lanes[targetLane].position.y,
            heartMoveSpeed * Time.deltaTime);
        heart.position = position;
    }

    private int NearestLane(float y)
    {
        int nearest = 0;
        float best = float.PositiveInfinity;
        for (int i = 0; i < lanes.Length; i++)
        {
            float distance = Mathf.Abs(lanes[i].position.y - y);
            if (distance < best) { nearest = i; best = distance; }
        }
        return nearest;
    }

    private void QueuePulse()
    {
        int lane = Random.value < aimedPulseChance
            ? NearestLane(heart.position.y) : Random.Range(0, lanes.Length);
        if (lane == lastLane) lane = (lane + 1) % lanes.Length;
        lastLane = lane;
        pending.Add(new PendingPulse { lane = lane, fromLeft = launchCount++ % 2 == 0 });
        PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
    }

    private void TickSignals(float dt)
    {
        ResetSignals();
        for (int i = pending.Count - 1; i >= 0; i--)
        {
            PendingPulse pulse = pending[i];
            pulse.time += dt;
            SpriteRenderer signal = pulse.fromLeft ? leftSignals[pulse.lane] : rightSignals[pulse.lane];
            float progress = Mathf.Clamp01(pulse.time / warningDuration);
            signal.color = Color.Lerp(new Color(1f, 0.3f, 0.65f, 0.6f), Color.white, progress);
            if (pulse.time < warningDuration) continue;
            foreach (HeartstringsProjectile projectile in projectiles)
            {
                if (projectile.IsFlying) continue;
                Transform exit = pulse.fromLeft ? rightSignals[pulse.lane].transform : leftSignals[pulse.lane].transform;
                projectile.Launch(this, signal.transform.position, exit.position.x, pulse.fromLeft);
                PrototypeAudio.Play(PrototypeAudio.Cue.Beam);
                break;
            }
            pending.RemoveAt(i);
        }
    }

    private void ResetSignals()
    {
        if (leftSignals != null)
            foreach (SpriteRenderer signal in leftSignals) if (signal != null) signal.color = idleSignalColor;
        if (rightSignals != null)
            foreach (SpriteRenderer signal in rightSignals) if (signal != null) signal.color = idleSignalColor;
    }

    public void HitHeart()
    {
        if (!IsRunning || !Alive() || damageCooldown > 0f) return;
        damageCooldown = hitGracePeriod;
        heartHealth.PlayHitEffect();
    }

    public void DodgedPulse()
    {
        if (!IsRunning || !Alive()) return;
        dodged++;
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(dodgePoints);
        PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
    }

    private int ActiveCount()
    {
        int count = 0;
        foreach (HeartstringsProjectile projectile in projectiles) if (projectile.IsFlying) count++;
        return count;
    }

    private bool Alive() { return heartHealth != null && heartHealth.RemainingLives > 0; }

    private void UpdateTimer()
    {
        if (timerText == null) return;
        timerText.text = (RemainingTime > 0f ? RemainingTime.ToString("0.0") + "s" : "LAST PULSES") +
            "  /  " + dodged + " DODGED";
    }

    private void Finish()
    {
        IsRunning = false;
        acceptingInput = false;
        pending.Clear();
        if (projectiles != null)
            foreach (HeartstringsProjectile projectile in projectiles) if (projectile != null) projectile.Retire();
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (arena != null) arena.SetActive(false);
        if (instructions != null) instructions.SetActive(false);
    }

    private void OnDisable() { Finish(); }

    private void LateUpdate()
    {
        if (IsRunning && Application.isFocused) HideCursor();
    }

    private static void HideCursor()
    {
        if (Cursor.lockState != CursorLockMode.Confined)
            Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (hasFocus && IsRunning) HideCursor();
    }
}
