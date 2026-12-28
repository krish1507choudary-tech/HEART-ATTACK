using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

// Shared arena and projectile pools for the five saved encounters.
[AddComponentMenu("Heart Attack/Boss Run")]
public sealed class HeartBossRun : MonoBehaviour
{
    [Serializable]
    public sealed class AttackSlot
    {
        public SpriteRenderer warning;
        public SpriteRenderer visual;
        [NonSerialized] public Vector2 from, to;
        [NonSerialized] public float age, delay, duration, width;
        [NonSerialized] public bool armed, hit;
        [NonSerialized] public Color beamColor;
        [NonSerialized] public bool isBeam, showWarning;
        [Tooltip("Saved scene cannon for opening beams only.")] public SpriteRenderer cannon;
        [NonSerialized] public Vector2? cannonOrigin;
    }

    [Header("Saved Scene Objects")]
    public HeartHitEffect heart;
    public HeartMouseControl normalMovement;
    public GameObject arena;
    public Transform boundsMin, boundsMax;
    public TMP_Text bossName;
    private SpriteRenderer boss;
    public GameObject hud;
    public TMP_Text actText, dashText;
    public TMP_Text waveLabel;
    [Tooltip("Five saved fills from left to right. Wave one drains the rightmost segment.")]
    public Image[] healthSegments = new Image[HeartBoss.WaveCount];
    [SerializeField] private Color barColor = new Color32(255, 207, 97, 255);
    public AttackSlot[] strings, sticks, blackHearts, beams, shots;

    [Header("Five bosses in encounter order")]
    public HeartBoss[] lineup = new HeartBoss[BossCount];
    [Min(0f)] public float clearPause = 1.5f;
    [SerializeField] private SpriteRenderer arenaFrame = null;
    [SerializeField] private AudioClip impactSound = null;
    [SerializeField] private AudioSource impactSource = null;

    [Header("Player and arena")]
    [Min(1f)] public float shotSpeed = 19f;
    [Min(1f)] public float moveSpeed = 9f;
    [Min(1f)] public float dashSpeed = 24f;
    [Min(.05f)] public float dashDuration = .17f;
    [Min(.1f)] public float dashCooldown = 2.1f;
    [Min(.05f)] public float heartRadius = .15f;
    [Min(.1f)] public float bossRadius = .5f;
    private const float BeamIgnition = .12f;
    private const float BeamFade = .18f;

    private const float FinalCurtainBeamDelay = .96f;
    private static readonly Color WarningStart = new Color(1f, .38f, .68f, .48f);
    private static readonly Color WarningEnd = new Color(1f, .86f, .96f, .92f);
    private Camera gameplayCamera;
    private HeartTrail trail;
    private Vector3 bossHome;
    private Quaternion bossHomeRotation;
    private Vector3 bossHomeScale;
    private Sequence bossPose;
    private Tween cameraShake;
    private Vector3 cameraHome;
    private bool? frameWasEnabled;
    private int volley;
    private bool hasBossHome;
    private Vector2 pointer, heading;
    private float dash, cooldown, invulnerable;
    private int health;
    private bool mouseActive;
    private Rect Bounds => Rect.MinMaxRect(boundsMin.position.x, boundsMin.position.y,
        boundsMax.position.x, boundsMax.position.y);

    private const int BossCount = 5;
    private string[] tauntPages;
    private int tauntPage, tauntGlyph;
    private float tauntTimer, tauntHold;
    private float recoveryTime;
    private Rect combatArea;
    private AudioClip dialogueBlip;
    private void OnDestroy()
    {
        if (dialogueBlip != null) Destroy(dialogueBlip);
    }


    private bool Ready()
    {
        if (arena == null || hud == null || heart == null || gameplayCamera == null ||
            boundsMin == null || boundsMax == null || actText == null || dashText == null ||
            bossName == null || waveLabel == null || healthSegments == null ||
            healthSegments.Length != HeartBoss.WaveCount || Array.Exists(healthSegments, part => !part) ||
            lineup == null || lineup.Length != BossCount)
            return false;
        for (int i = 0; i < lineup.Length; i++)
        {
            if (lineup[i] == null || !lineup[i].Configured()) return false;
            for (int j = 0; j < i; j++)
                if (lineup[i] == lineup[j]) return false;
        }
        if (beams == null || beams.Length < 3 || !oxygenRing || !oxygenCore || !dimmer ||
            !ValidPool(walls,2) || !ValidPool(pools,4) || !ValidPool(cells,CellCapacity) || !ValidPool(sparks,12)) return false;
        foreach (var slot in beams)
            if (slot == null || slot.cannon == null) return false;
        return true;
    }

    private static bool ValidPool(SpriteRenderer[] pool, int size) =>
        pool != null && pool.Length == size && Array.TrueForAll(pool, a => a != null && a.sprite != null);

    public IEnumerator Play()
    {
        gameplayCamera = Camera.main;
        if (!Ready())
        {
            Debug.LogError("Check Boss Run references, five bosses, their five waves and the three beam cannons.", this);
            yield break;
        }

        if (normalMovement != null) normalMovement.enabled = false;
        Cursor.visible = false;
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) { trail.Clear(); trail.Emitting = true; }
        if (arenaFrame != null)
        {
            // Hide the legacy arena border throughout the boss run.
            frameWasEnabled = arenaFrame.enabled;
            arenaFrame.enabled = false;
        }
        cameraHome = gameplayCamera.transform.localPosition;
        foreach (var entry in lineup) entry.gameObject.SetActive(false);
        ClearAttacks();
        ResetSlots(shots);
        arena.SetActive(true);
        hud.SetActive(true);

        for (int i = 0; i < lineup.Length && heart.RemainingLives > 0; i++)
        {
            yield return ShowBossIntro(lineup[i], i);
            yield return Fight(lineup[i], i);
            ResetPose();
            lineup[i].SelectWave(-1);
            lineup[i].gameObject.SetActive(false);
        }
        Finish();
    }

    private GameObject introCanvas;

    private static readonly string[] IntroLines =
    {
        "You want through? Move me.",
        "One drop is all I need.",
        "Try dancing to this rhythm.",
        "How long can you hold your breath?",
        "Let me hear your last beat."
    };

    private static readonly string[] IntroHints =
    {
        "Slip between the golden drops.",
        "Watch for fragments from the sides.",
        "Watch the timing change between shocks.",
        "Collect the blue rings to catch your breath.",
        "Save your dash for the crossing beams."
    };

    private void CloseBossIntro()
    {
        if (!introCanvas) return;
        introCanvas.SetActive(false);
        Destroy(introCanvas);
        introCanvas = null;
    }

    private IEnumerator ShowBossIntro(HeartBoss entry, int index)
    {
        CloseBossIntro();
        introCanvas = new GameObject("Boss introduction", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        var canvas = introCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32000;
        var scaler = introCanvas.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1100, 680);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;

        RectTransform Place(string label, float x, float y, float width, float height)
        {
            var rect = (RectTransform)new GameObject(label, typeof(RectTransform)).transform;
            rect.SetParent(canvas.transform, false);
            rect.anchorMin = rect.anchorMax = new Vector2(.5f, 1f);
            rect.anchoredPosition = new Vector2(x, -y);
            rect.sizeDelta = new Vector2(width, height);
            return rect;
        }

        RectTransform Art(string label, Sprite sprite, Color color, float x, float y, float size)
        {
            var rect = Place(label, x, y, size, size);
            var image = rect.gameObject.AddComponent<Image>();
            image.sprite = sprite;
            image.color = color;
            image.raycastTarget = false;
            return rect;
        }

        TextMeshProUGUI Caption(string label, string text, float y, float size, Color color)
        {
            var line = Place(label, 0, y, 1060, size * 2).gameObject.AddComponent<TextMeshProUGUI>();
            line.font = bossName.font;
            line.fontSize = size;
            line.alignment = TextAlignmentOptions.Center;
            line.textWrappingMode = TextWrappingModes.NoWrap;
            line.raycastTarget = false;
            line.color = color;
            line.text = text;
            return line;
        }

        try
        {
            var accent = Color.Lerp(entry.accent, Color.white, index == 2 ? .38f : .21f);
            Color muted = new Color32(196, 177, 223, 255);
            // Only the boss HUD is replaced. The arena, score and player lives stay visible.
            hud.SetActive(false);
            bossName.text = string.Empty;
            Art("Halo", dimmer.sprite, new Color(accent.r, accent.g, accent.b, .22f), 0, 114, 310);
            var ring = Art("Orbit", oxygenRing.sprite, new Color(1, 1, 1, .58f), 0, 114, 174);
            var portrait = Art("Portrait", entry.artwork.sprite, Color.white, 0, 114, 140);
            var image = portrait.GetComponent<Image>();
            image.preserveAspect = true;
            Caption("Encounter", $"BOSS  {index + 1:00} / {lineup.Length:00}", 16, 13, accent);
            var title = Caption("Name", entry.displayName.ToUpperInvariant(), 213, 24, accent);
            var line = Caption("Dialogue", IntroLines[index], 242, 15, Color.white);
            Caption("Hint", IntroHints[index], 265, 12, muted);
            var skip = Caption("Skip", "ENTER TO SKIP", 0, 12, muted).rectTransform;
            skip.anchorMin = skip.anchorMax = new Vector2(.5f, 0);
            skip.anchoredPosition = new Vector2(0, 18);
            int shown = 0;
            for (float time = 0; time < 3.8f && introCanvas && heart.RemainingLives > 0; time += Time.deltaTime)
            {
                var keyboard = Keyboard.current;
                if (time > .1f && keyboard != null &&
                    (keyboard.enterKey.wasPressedThisFrame || keyboard.numpadEnterKey.wasPressedThisFrame))
                    break;
                float reveal = Mathf.SmoothStep(0, 1, time * 1.7f);
                portrait.localScale = Vector3.one * Mathf.Lerp(1.22f, 1f, reveal);
                image.color = new Color(1, 1, 1, reveal);
                ring.localRotation = Quaternion.Euler(0, 0, -7.45f * time);
                title.rectTransform.anchoredPosition = new Vector2((1f - reveal) * 70, -213);
                int count = Mathf.Clamp(Mathf.FloorToInt((time - .45f) * 25), 0, line.text.Length);
                if (count / 2 > shown / 2) PlayDialogueBlip();
                line.maxVisibleCharacters = shown = count;
                yield return null;
            }
        }
        finally
        {
            CloseBossIntro();
            if (hud && isActiveAndEnabled) hud.SetActive(true);
        }
    }


    private void BeginWaveGauge(int wave)
    {
        waveLabel.text = $"WAVE {wave + 1}/{HeartBoss.WaveCount}";
        waveLabel.color = barColor;
        for (int i = 0; i < healthSegments.Length; i++)
        {
            Image fill = healthSegments[i];
            fill.color = barColor;
            fill.rectTransform.anchorMax = new Vector2(i < healthSegments.Length - wave ? 1f : 0f, 1f);
        }
    }

    private IEnumerator Fight(HeartBoss entry, int index)
    {
        current = entry;
        // Keep player movement and manual firing consistent across all five encounters.
        recoveryTime = index switch { 0 => 1.5f, 1 => 1.2f, 2 => 1.05f, 3 => .95f, _ => .8f };
        float cadence = index switch { 0 => 1f, 1 => .84f, 2 => .8f, 3 => .75f, _ => .65f };
        hitIndex = 0;
        energy = 100f;
        boss = entry.artwork;
        initialTint = boss.color;
        bossHome = boss.transform.localPosition;
        bossHomeRotation = boss.transform.localRotation;
        bossHomeScale = boss.transform.localScale;
        hasBossHome = true;
        entry.gameObject.SetActive(true);
        bossName.text = entry.displayName.ToUpperInvariant();
        if (index == 0)
        {
            Rect area = Bounds;
            SetHeartPosition(new Vector2(area.center.x, area.yMin + area.height * .25f));
        }
        if (trail != null) trail.Clear();
        pointer = Input.mousePosition;
        mouseActive = false;
        heading = Vector2.up;
        dash = cooldown = invulnerable = 0f;
        trackingAttacks = index >= 1;

        for (int i = 0; i < entry.waves.Length; i++)
        {
            HeartBossWave wave = entry.waves[i];
            entry.SelectWave(i);
            volley = 0;
            health = wave.Health;
            BeginWaveGauge(i);
            RectTransform liveFill = healthSegments[healthSegments.Length - 1 - i].rectTransform;
            int pattern = (int)wave.attack;
            elapsed = nextBubble = drainClock = 0f;
            displayedEnergy = -1;
            needsAir = (pattern >= 15 && pattern <= 20) || pattern == 24;
            actText.text = string.Empty;
            PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
            PoseBoss(.14f, i == 4 ? -8f : -4f, new Vector2(.94f, 1.09f), .18f, .38f);
            if (!string.IsNullOrEmpty(wave.taunt))
                ShowTaunt(new[] { wave.taunt }, speechHold);
            // Keep player input live, but wait for the new boss to finish speaking.
            bool introducing = index > 0 && i == 0 && tauntPages != null;
            hitReady = Time.time + .6f;
            float nextAttack = Mathf.Max(pattern == 24 ? 1.55f : 0f, wave.firstAttackDelay);
            while (health > 0 && heart.RemainingLives > 0)
            {
                float dt = Time.deltaTime;
                if (dt <= 0f) { yield return null; continue; }
                TickTaunt(dt);
                Rect activeArea = combatArea = PlayArea();
                MoveHeart(dt, activeArea);
                if (FirePressed())
                {
                    Vector2 origin = heart.transform.position;
                    Vector2 target = boss.transform.position;
                    Launch(shots, origin, target + (target - origin).normalized * 2f, shotSpeed, 0f, .1f);
                }

                int previousHealth = health;
                TickSlots(shots, dt, true);
                if (previousHealth != health)
                    liveFill.anchorMax = new Vector2(Mathf.Clamp01((float)health / wave.Health), 1f);
                if (health <= 0) break;
                if (introducing && tauntPages != null)
                {
                    yield return null;
                    continue;
                }
                introducing = false;
                float enemyDelta = dt * Mathf.Clamp(wave.tempo, .7f, 1.25f);
                TickBiology(enemyDelta, activeArea, pattern);
                if (heart.RemainingLives <= 0) break;
                nextAttack -= enemyDelta;
                if (nextAttack <= 0f) nextAttack = StartPattern(pattern, activeArea) * cadence;
                TickSlots(strings, enemyDelta);
                TickSlots(sticks, enemyDelta);
                TickSlots(blackHearts, enemyDelta);
                TickSlots(beams, enemyDelta);
                yield return null;
            }

            ClearAttacks();
            CloseTaunt();
            ClearEffects();
            ResetSlots(shots);
            if (heart.RemainingLives <= 0) yield break;
            if (wave.restoreLifeOnClear) heart.RestoreLife();
            yield return null;
        }

        if (index == lineup.Length - 1) yield return LastBeat();
        if (heart.RemainingLives <= 0) yield break;
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(entry.victoryPoints);
        yield return Defeat();
    }

    private void PoseBoss(float lift, float tilt, Vector2 stretch, float snap, float settle)
    {
        bossPose?.Kill();
        Transform body = boss.transform;
        Vector3 scale = Vector3.Scale(bossHomeScale, new Vector3(stretch.x, stretch.y, 1f));
        bossPose = DOTween.Sequence().SetAutoKill(false);
        bossPose.Append(body.DOLocalMoveY(bossHome.y + lift, snap).SetEase(Ease.OutCubic));
        bossPose.Join(body.DOLocalRotateQuaternion(bossHomeRotation * Quaternion.Euler(0f, 0f, tilt), snap)
            .SetEase(Ease.OutCubic));
        bossPose.Join(body.DOScale(scale, snap).SetEase(Ease.OutCubic));
        if (settle <= 0f) return;
        bossPose.AppendInterval(.06f);
        bossPose.Append(body.DOLocalMoveY(bossHome.y, settle).SetEase(Ease.OutQuart));
        bossPose.Join(body.DOLocalRotateQuaternion(bossHomeRotation, settle).SetEase(Ease.OutQuart));
        bossPose.Join(body.DOScale(bossHomeScale, settle).SetEase(Ease.OutQuart));
    }

    private void PlayBeamImpact(bool heavy)
    {
        PrototypeAudio.Play(PrototypeAudio.Cue.Beam);
        if (impactSound != null && impactSource != null)
        {
            impactSource.PlayOneShot(impactSound, heavy ? .57f : .34f);
        }
        if (gameplayCamera != null)
        {
            cameraShake?.Kill();
            Transform view = gameplayCamera.transform;
            view.localPosition = cameraHome;
            float strength = heavy ? .075f : .048f;
            cameraShake = view.DOShakePosition(heavy ? .23f : .16f,
                new Vector3(strength, strength * .45f, 0f), 12, 50f).SetAutoKill(false);
        }
    }

    private static bool FirePressed() =>
        (Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame) ||
        (Keyboard.current != null && Keyboard.current.zKey.wasPressedThisFrame);

    private void MoveHeart(float dt, Rect area)
    {
        cooldown = Mathf.Max(0f, cooldown - dt);
        dash = Mathf.Max(0f, dash - dt);
        invulnerable = Mathf.Max(0f, invulnerable - dt);
        Vector2 position = heart.transform.position;
        Vector2 currentPointer = Input.mousePosition;
        if (currentPointer != pointer) mouseActive = true;
        pointer = currentPointer;
        Vector2 keyboard = new Vector2(
            Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
            Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
        float speed = slowdown > 0 ? moveSpeed * .45f : moveSpeed;
        Vector2 step = keyboard.normalized * (speed * dt);
        if (keyboard != Vector2.zero) mouseActive = false;
        else if (mouseActive)
        {
            float depth = gameplayCamera.WorldToScreenPoint(heart.transform.position).z;
            Vector2 target = gameplayCamera.ScreenToWorldPoint(new Vector3(pointer.x, pointer.y, depth));
            if (cameraShake != null && cameraShake.IsPlaying())
            {
                Transform view = gameplayCamera.transform;
                Vector3 shake = view.localPosition - cameraHome;
                target -= (Vector2)(view.parent == null ? shake : view.parent.TransformVector(shake));
            }
            step = Vector2.ClampMagnitude(ClampToArena(target, area) - position, speed * dt);
        }

        if (dash <= 0f && step.sqrMagnitude > .000001f) heading = step.normalized;
        if (cooldown <= 0f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift) ||
            Input.GetKeyDown(KeyCode.RightShift)))
        {
            dash = dashDuration;
            cooldown = dashCooldown;
            PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
        }
        if (dash > 0f) step = heading * (dashSpeed * dt);
        SetHeartPosition(ClampToArena(position + step, area));
        dashText.text = cooldown > 0f
            ? $"LMB / Z · FIRE     DASH {cooldown:0.0}s"
            : "LMB / Z · FIRE     SPACE / SHIFT · DASH";
    }

    private static int Axis(KeyCode positive, KeyCode positiveArrow, KeyCode negative, KeyCode negativeArrow)
    {
        return (Input.GetKey(positive) || Input.GetKey(positiveArrow) ? 1 : 0)
            - (Input.GetKey(negative) || Input.GetKey(negativeArrow) ? 1 : 0);
    }

    private Vector2 ClampToArena(Vector2 value, Rect area) => new Vector2(
        Mathf.Clamp(value.x, area.xMin + heartRadius, area.xMax - heartRadius),
        Mathf.Clamp(value.y, area.yMin + heartRadius, area.yMax - heartRadius));

    private void SetHeartPosition(Vector2 value) =>
        heart.transform.position = new Vector3(value.x, value.y, heart.transform.position.z);

    [Header("Speech and transitions")]
    public CanvasGroup tauntPanel;
    public TMP_Text tauntText, tauntSecondLine;
    [Min(0f)] public float speechHold = 1.05f;
    [Range(.01f, .1f)] public float letterDelay = .045f;
    [Range(0f, 1f)] public float dialogueVolume = .32f;
    [Min(.3f)] public float defeatDuration = 1.35f;
    public SpriteRenderer[] sparks;
    [Header("Saved biological effects")]
    public SpriteRenderer[] walls, pools, cells;
    public SpriteRenderer oxygenRing, oxygenCore, dimmer;
    [Range(5f, 20f)] public float oxygenDrain = 11f;
    [Min(1f)] public float oxygenPickup = 40f;

    private HeartBoss current;
    private int hitIndex;
    private float hitReady;
    private Color initialTint;
    private float energy, nextBubble, slowdown, elapsed, drainClock;
    private int displayedEnergy;
    private bool needsAir;
    private readonly float[] poolTime = new float[4];
    private const int CellCapacity = 48;
    private bool trackingAttacks;
    private readonly bool[] locked = new bool[CellCapacity];
    [Header("Targeting - Thrombus onwards")]
    [Tooltip("Time to dodge after a projectile or warning stops following the heart.")]
    [Range(.1f, .45f)] public float aimLockSeconds = .22f;
    private readonly Vector2[] cellSpeed = new Vector2[CellCapacity];
    private readonly float[] scatterDuration = new float[CellCapacity];
    private readonly float[] cellTime = new float[CellCapacity];
    private readonly int[] cellKind = new int[CellCapacity];
    private const int Drop = 0, Clot = 1, Fragment = 2, Charge = 3, Spark = 4, Shadow = 5;
    private static readonly Color Amber = new Color(1f,.64f,.1f);
    private static readonly Color Crimson = new Color(1f,.13f,.26f);
    private static readonly Color Cyan = new Color(.15f,1f,.96f);
    private static readonly Color Violet = new Color(.59f,.36f,1f);

    private static void Draw(SpriteRenderer art, Vector2 at, float width, float height, Color tint)
    {
        Vector2 size = art.sprite.bounds.size;
        art.transform.localScale = new Vector3(width / size.x, height / size.y, 1f);
        Place(art.transform, at, 0f);
        art.color = tint;
        if (!art.gameObject.activeSelf) art.gameObject.SetActive(true);
    }

    private void ClearEffects()
    {
        foreach (var group in new[] { walls, pools, cells, sparks })
            if (group != null) foreach (var art in group)
                if (art != null) art.gameObject.SetActive(false);
        if (oxygenCore != null) oxygenCore.gameObject.SetActive(false);
        if (oxygenRing != null) oxygenRing.gameObject.SetActive(false);
        if (dimmer != null) dimmer.gameObject.SetActive(false);
        Array.Clear(poolTime, 0, poolTime.Length);
        Array.Clear(cellTime, 0, cellTime.Length);
        slowdown = 0f;
    }

    private void Hurt()
    {
        if (dash > 0f || invulnerable > 0f || heart.RemainingLives <= 0) return;
        invulnerable = recoveryTime;
        heart.PlayHitEffect();
        if (heart.RemainingLives > 0 && Time.time >= hitReady && tauntPages == null &&
            current.hitTaunts != null && current.hitTaunts.Length > 0)
        {
            ShowTaunt(new[] { current.hitTaunts[hitIndex++ % current.hitTaunts.Length] }, .85f);
            hitReady = Time.time + 4.5f;
        }
    }

    private IEnumerator Defeat()
    {
        CloseTaunt();
        bossPose?.Kill();
        bossPose = null;
        var body = boss.transform;
        body.localRotation = bossHomeRotation;
        body.localScale = bossHomeScale;
        dashText.text = actText.text = string.Empty;
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        float duration = Mathf.Max(.3f, defeatDuration);
        for (float time = 0; time < duration; time += Time.deltaTime)
        {
            float t = time / duration;
            float collapse = Mathf.SmoothStep(0f,1f,Mathf.InverseLerp(.35f, .86f,t));
            float shake = Mathf.Sin(t * 76f) * .075f * (1f-collapse);
            body.localPosition = bossHome + new Vector3(shake, .19f * Mathf.Sin(t*5f) - .28f*collapse,0);
            body.localRotation = bossHomeRotation * Quaternion.Euler(0,0,-21f*collapse);
            float scale = (1f-collapse) * (1f + .16f * Mathf.Sin(6f*t));
            body.localScale = bossHomeScale * scale;
            Color tint = Color.Lerp(initialTint, new Color(1f,.2f,.32f), Mathf.PingPong(t*6f,1f));
            tint.a = initialTint.a * (1f-collapse);
            boss.color = tint;
            if (t >= .39f)
            {
                float f = (t-.39f)/.61f;
                for(int i=0;i<sparks.Length;i++)
                {
                    float a = i * 2.39996f;
                    Vector2 d = new Vector2(Mathf.Cos(a)*2.35f, Mathf.Sin(a)*1.15f);
                    float sz = (.15f + .07f * (i%3)) * (1f-f);
                    Color color = i%2==0 ? current.accent : Color.white;
                    color.a = 1f-f;
                    Draw(sparks[i], (Vector2)body.position + d * Mathf.Sqrt(f), sz, sz, color);
                }
            }
            yield return null;
        }
        ClearEffects();
        current.gameObject.SetActive(false);
        bossName.text = current.displayName.ToUpperInvariant() + " DEFEATED";
        yield return new WaitForSeconds(Mathf.Max(0, clearPause));
        bossName.text = "";
    }

    private IEnumerator LastBeat()
    {
        CloseTaunt();
        bossPose?.Kill();
        bossPose = null;
        SetHeartPosition(Bounds.center);
        if (trail != null) trail.Clear();
        dashText.text = "SPACE / CLICK  ·  5 PULSES IN A ROW";
        int good = 0, last = -1, checkedBeat = 0;
        float time = 0;
        while (good < 5 && heart.RemainingLives > 0)
        {
            float nearest = Mathf.Round(time);
            float error = Mathf.Abs(time-nearest);
            const float window = .14f;
            if (time > checkedBeat + 1 + window)
            {
                checkedBeat++;
                if (last < checkedBeat) good = 0;
            }
            bool inTime = nearest >= 1 && error <= window;
            float size = .95f + 5f * error;
            Draw(oxygenRing,Bounds.center,size,size,inTime ? Cyan : Crimson);
            actText.text = inTime ? "TAP NOW" : "FIND THE BEAT";
            for(int j=0;j<5;j++)
                Draw(sparks[j], Bounds.center+new Vector2((j-2)*.54f,-1.67f),.33f,.33f,
                    j<good ? Cyan : new Color(.46f,.35f,.47f));
            if (Time.deltaTime > 0f && (Input.GetKeyDown(KeyCode.Space) ||
                Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Z)))
            {
                if (!inTime) good = 0;
                else if (last != (int)nearest)
                {
                    last = (int)nearest;
                    good++;
                    PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
                }
            }
            yield return null;
            time += Time.deltaTime;
        }
        ClearEffects();
    }

    private void ShowTaunt(string[] pages, float hold)
    {
        if (tauntPanel == null || tauntText == null || tauntSecondLine == null || pages.Length == 0) return;
        tauntPages = pages;
        tauntPage = 0;
        tauntHold = hold;
        tauntPanel.gameObject.SetActive(true);
        tauntPanel.alpha = 1f;
        BeginTauntPage();
    }

    private void BeginTauntPage()
    {
        tauntGlyph = 0;
        tauntTimer = .05f;
        string page = tauntPages[tauntPage];
        int lineBreak = page.IndexOf('\n');
        tauntText.maxVisibleCharacters = 0;
        tauntSecondLine.maxVisibleCharacters = 0;
        tauntText.text = lineBreak < 0 ? page : page.Substring(0, lineBreak);
        tauntSecondLine.text = lineBreak < 0 ? string.Empty : page.Substring(lineBreak + 1);
        tauntText.ForceMeshUpdate();
        tauntSecondLine.ForceMeshUpdate();
    }

    private void TickTaunt(float dt)
    {
        if (tauntPages == null) return;
        int firstCount = tauntText.textInfo.characterCount;
        int secondCount = tauntSecondLine.textInfo.characterCount;
        int count = firstCount + secondCount;
        tauntTimer -= dt;
        while (tauntTimer <= 0f)
        {
            if (tauntGlyph >= count)
            {
                if (++tauntPage < tauntPages.Length) BeginTauntPage();
                else CloseTaunt();
                return;
            }

            bool firstLine = tauntGlyph < firstCount;
            TMP_Text line = firstLine ? tauntText : tauntSecondLine;
            int index = firstLine ? tauntGlyph : tauntGlyph - firstCount;
            char glyph = line.textInfo.characterInfo[index].character;
            line.maxVisibleCharacters = index + 1;
            tauntGlyph++;
            if (char.IsLetterOrDigit(glyph) && (tauntGlyph & 1) == 1) PlayDialogueBlip();
            tauntTimer += tauntGlyph == count ? tauntHold : glyph switch
            {
                '.' or '?' or '!' => .15f,
                ',' => .085f,
                _ when tauntGlyph == firstCount => .15f,
                ' ' => .012f,
                _ => letterDelay
            };
        }
    }

    private void PlayDialogueBlip()
    {
        if (dialogueBlip == null)
        {
            const int rate = 24000, length = 720;
            var samples = new float[length];
            for (int i = 0; i < length; i++)
            {
                float progress = i / (float)length;
                samples[i] = Mathf.Sin(i * (.16f + progress * .014f)) * Mathf.Sin(progress * Mathf.PI);
            }
            dialogueBlip = AudioClip.Create("Boss dialogue blip", length, 1, rate, false);
            dialogueBlip.SetData(samples, 0);
        }
        if (impactSource != null) impactSource.PlayOneShot(dialogueBlip, dialogueVolume);
    }

    private void CloseTaunt()
    {
        tauntPages = null;
        if (tauntText != null)
        {
            tauntText.maxVisibleCharacters = 0;
            tauntText.text = string.Empty;
        }
        if (tauntSecondLine != null)
        {
            tauntSecondLine.maxVisibleCharacters = 0;
            tauntSecondLine.text = string.Empty;
        }
        if (tauntPanel != null) tauntPanel.gameObject.SetActive(false);
    }

    // The hidden frame no longer limits movement. Keep combat and pickups
    // inside the same screen area, clear of the top HUD and bottom hint.
    private Rect PlayArea()
    {
        Transform parent = gameplayCamera.transform.parent;
        Vector2 center = parent == null ? cameraHome : parent.TransformPoint(cameraHome);
        float halfHeight = gameplayCamera.orthographicSize;
        float halfWidth = halfHeight * gameplayCamera.aspect;
        return Rect.MinMaxRect(center.x - halfWidth, center.y - halfHeight * .88f,
                               center.x + halfWidth, center.y + halfHeight * .76f);
    }

    private void AddPool(Vector2 at)
    {
        for(int i=0;i<pools.Length;i++)
        {
            if(poolTime[i]>0)continue;
            pools[i].transform.position = at;
            poolTime[i]=3.2f;
            return;
        }
    }

    // A large clot absorbs one player shot. A second hit breaks it before it bursts.
    private readonly bool[] chipped = new bool[CellCapacity];
    private bool BlockedByClot(Vector2 from, Vector2 to)
    {
        for (int i = 0; i < cells.Length; i++)
        {
            if (cellKind[i] != Clot || cellTime[i] <= 0f || !cells[i].gameObject.activeSelf) continue;
            if (SegmentDistanceSquared(cells[i].transform.position, from, to) > .42f * .42f) continue;
            if (chipped[i])
            {
                cellTime[i] = 0f;
                cells[i].gameObject.SetActive(false);
                PrototypeAudio.Play(PrototypeAudio.Cue.Block);
            }
            else chipped[i] = true;
            return true;
        }
        return false;
    }

    private void Emit(Vector2 at, Vector2 velocity, int kind, float scatter = 0f)
    {
        for(int i=0;i<cells.Length;i++)
        {
            if(cellTime[i]>0)continue;
            cellTime[i]=.001f;
            cellKind[i]=kind;
            chipped[i]=false;
            locked[i]=false;
            scatterDuration[i] = scatter;
            cellSpeed[i]=velocity;
            cells[i].transform.position=at;
            return;
        }
    }

    private void Spray(Vector2 origin,Vector2 target,int count,float spread,float speed,int kind)
    {
        Vector2 dir=(target-origin).normalized;
        if(dir.sqrMagnitude<.001f)dir=Vector2.down;
        for(int i=0;i<count;i++)
        {
            float a=(i-(count-1)*.5f)*spread;
            Emit(origin,Quaternion.Euler(0,0,a)*dir*speed,kind);
        }
    }

    // Open into a ring before pursuing. Shift the ring inward near a wall
    // so edge bursts still have six distinct, reachable paths.
    private void SplitClot(Vector2 origin, Vector2 target)
    {
        const float radius = 1.65f;
        const float inset = radius + .15f;
        Vector2 center = new Vector2(
            Mathf.Clamp(origin.x, combatArea.xMin + inset, combatArea.xMax - inset),
            Mathf.Clamp(origin.y, combatArea.yMin + inset, combatArea.yMax - inset));
        Vector2 forward = (target - origin).normalized;
        for (int i = 0; i < 6; i++)
        {
            // Alternate sides, sending the nearest pair in first.
            float angle = (30f + 60f * (i / 2)) * (i % 2 == 0 ? 1f : -1f);
            Vector2 spoke = Quaternion.Euler(0f, 0f, angle) * forward;
            float duration = .36f + .06f * i;
            Vector2 destination = center + spoke * radius;
            Emit(origin, (destination - origin) / duration, Fragment, duration);
        }
    }

    // Preserve the initial fan, then converge on the moving heart. A committed
    // shot continues straight, so a well-timed sidestep or dash still works.
    private Vector2 Pursue(int i, Vector2 from, Vector2 target, float age, float dt)
    {
        Vector2 initial = cellSpeed[i];
        if (locked[i]) return initial;
        int kind = cellKind[i];
        Vector2 delta = target - from;
        float distance = delta.magnitude;
        float scatter = scatterDuration[i];
        if (scatter > 0f && age - dt < scatter)
        {
            // Ease out along the spoke, even if a frame straddles its endpoint.
            if (dt <= 0f) return Vector2.zero;
            float t0 = Mathf.Clamp01((age - dt) / scatter);
            float t1 = Mathf.Clamp01(age / scatter);
            return initial * ((t1 - t0) * (2f - t0 - t1) * scatter / dt);
        }
        float speed = scatter > 0f ? 4.1f : initial.magnitude;
        if (kind == Charge)
            speed *= Mathf.Lerp(.23f, 2f, Mathf.InverseLerp(.4f, .95f, age));
        if (kind == Shadow) speed = Mathf.Lerp(speed, 3.7f, Mathf.Clamp01(age));
        Vector2 aim = delta / Mathf.Max(distance, .0001f);
        // Tiny hearts need to aim closer in or even slow movement avoids the whole burst.
        float lockTime = scatter > 0f ? aimLockSeconds * .5f : aimLockSeconds;
        if (distance <= .3f + speed * (lockTime + dt))
        {
            locked[i] = true;
            return cellSpeed[i] = aim * speed;
        }

        float fan = scatter > 0f ? 0f : Mathf.Clamp01(1f - age / .48f);
        Vector2 side = new Vector2(-aim.y, aim.x);
        float bend = Vector2.Dot(initial.normalized, side) * fan;
        if (kind == Spark)
            bend += .75f * Mathf.Sin(13f * age) * Mathf.Clamp01((distance - 1f) * .5f);
        Vector2 velocity = (aim + side * bend).normalized * speed;
        // Keep lateral offsets from sending edge spawns straight offscreen.
        Vector2 next = from + velocity * dt;
        if (!combatArea.Contains(next)) return aim * speed;
        return velocity;
    }

    private void TickBiology(float dt,Rect area,int pattern)
    {
        elapsed+=dt;
        slowdown=Mathf.Max(0,slowdown-dt);
        Vector2 pos=heart.transform.position;
        for(int i=0;i<pools.Length;i++)
        {
            if(poolTime[i]<=0)continue;
            float remaining=poolTime[i]-=dt;
            Vector2 center=pools[i].transform.position;
            center.x = Mathf.Clamp(center.x, area.xMin + .86f, area.xMax - .86f);
            bool live=remaining<2.45f;
            Color color=Amber;
            color.a=live ? .9f : .34f;
            Draw(pools[i],center,live?3f:2f,live?3f:2f,color);
            if(live && dash<=0 && Vector2.Distance(center,pos)<.86f)slowdown=.35f;
            if(remaining<=0)pools[i].gameObject.SetActive(false);
        }

        for(int i=0;i<cells.Length;i++)
        {
            if(cellTime[i]<=0)continue;
            var art=cells[i];
            int kind=cellKind[i];
            float age=cellTime[i]+=dt;
            Vector2 before=art.transform.position;
            Vector2 v = trackingAttacks ? Pursue(i, before, pos, age, dt) : cellSpeed[i];
            Vector2 point=before+v*dt;
            float size=kind==Clot ? .95f : kind==Fragment ? .28f : kind==Charge ? .6f : .43f;
            Color tint=kind==Drop?Amber:kind==Spark?Cyan:kind==Shadow?Violet:Crimson;
            if (kind == Clot && chipped[i]) tint = Color.Lerp(Crimson,Color.white,.6f);
            Draw(art,point,size,size,tint);
            float radius=heartRadius+size*.4f;
            bool contact=SegmentDistanceSquared(pos,before,point)<=radius*radius;
            bool split=kind==Clot && age>.85f;
            bool outside=point.x<area.xMin-.1f||point.x>area.xMax+.1f||point.y<area.yMin-.1f||point.y>area.yMax+.1f;
            if(contact||split||outside||age>(trackingAttacks ? 8f : 5f))
            {
                cellTime[i]=0;
                art.gameObject.SetActive(false);
                if(contact)Hurt();
                else if(split&&!outside)
                    SplitClot(point, pos);
            }
        }
        if(needsAir)
        {
            energy=Mathf.Max(0,energy-oxygenDrain*dt);
            if(!oxygenRing.gameObject.activeSelf && (nextBubble-=dt)<=0)
            {
                float x=Mathf.Clamp(pos.x+Random.Range(-4f,4f),area.xMin+.65f,area.xMax-.65f);
                float y=pos.y>area.center.y?area.yMin+1.2f:area.yMax-1.2f;
                Draw(oxygenRing,new Vector2(x,y),.92f,.92f,Cyan);
                Draw(oxygenCore,new Vector2(x,y),.43f,.43f,Cyan);
            }
            // Keep an uncollected pickup reachable when the viewport changes.
            Vector2 pickup = oxygenRing.transform.position;
            pickup.x = Mathf.Clamp(pickup.x, area.xMin+.65f, area.xMax-.65f);
            pickup.y = Mathf.Clamp(pickup.y, area.yMin+.65f, area.yMax-.65f);
            oxygenRing.transform.position = oxygenCore.transform.position = pickup;
            if(oxygenRing.gameObject.activeSelf && Vector2.Distance(oxygenRing.transform.position,pos)<.65f)
            {
                energy=Mathf.Min(100,energy+oxygenPickup);
                oxygenRing.gameObject.SetActive(false);
                oxygenCore.gameObject.SetActive(false);
                nextBubble=2.4f;
                PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
            }
            if(energy<=0 && (drainClock-=dt)<=0){Hurt();drainClock=1.8f;}
            int percent=Mathf.CeilToInt(energy);
            if(displayedEnergy!=percent)
            {
                actText.text="OXYGEN  "+percent+"%   ·   COLLECT CYAN RINGS";
                displayedEnergy=percent;
            }
            Draw(dimmer,area.center,area.width,area.height,new Color(.04f,.02f,.1f,.52f*(1f-energy*.01f)));
        }
    }

    private void Shock(Vector2 point,float degrees,float delay=.88f)
    {
        Vector2 axis=Quaternion.Euler(0,0,degrees)*Vector2.right*22f;
        Begin(beams,point-axis,point+axis,delay,.36f,.42f,true);
    }

    private float StartPattern(int pattern, Rect area)
    {
        int i=volley++;
        int sign=i%2==0?1:-1;
        Vector2 aim=heart.transform.position;
        Vector2 top=new Vector2(boss.transform.position.x,area.yMax);
        Vector2 side=new Vector2(sign==1?area.xMin:area.xMax,Mathf.Clamp(aim.y,area.yMin+.5f,area.yMax-.5f));
        Vector2 other=new Vector2(sign==1?area.xMax:area.xMin,area.center.y);
        // The player can now reach every edge, including during the first fight.
        if (Vector2.Distance(side, aim) < 2f || Vector2.Distance(other, aim) < 2f)
        {
            side.x = aim.x < area.center.x ? area.xMax : area.xMin;
            other = new Vector2(side.x, aim.y < area.center.y ? area.yMax : area.yMin);
        }
        if (Vector2.Distance(top, aim) < 2f)
            top.x = aim.x < area.center.x ? area.xMax - 1f : area.xMin + 1f;
        PoseBoss(.12f,-6f*sign,new Vector2(1.06f,.94f),.14f,.32f);
        // Alternate double and single shocks so fading beams fit the three saved slots.
        switch(pattern)
        {
            case 0:
                Spray(top, aim, 3, 19, 3.1f, Drop);
                return 1.45f;
            case 1:
                AddPool(aim);
                Spray(side, aim, 2, 12, 3.7f, Drop);
                return 1.55f;
            case 2:
                Spray(side, aim, 3, 15, 3.4f, Drop);
                Spray(other, aim, 2, 18, 3.4f, Drop);
                return 1.65f;
            case 3:
                AddPool(aim);
                Spray(top, aim, 5, 16, 3.9f, Drop);
                return 1.35f;
            case 4:
                AddPool(aim);
                Spray(top, aim, 4, 19, 4, Drop);
                Spray(side, aim, 2, 14, 3.6f, Drop);
                return 1.38f;
            case 5:
                Spray(side, aim, 2, 24, 4.4f, Fragment);
                Spray(top, aim, 1, 0, 2.7f, Clot);
                return 1.86f;
            case 6:
                Spray(side, aim, 3, 15, 4.8f, Charge);
                Spray(other, aim, 1, 0, 2.9f, Clot);
                return 2f;
            case 7:
                Spray(side, aim, 1, 0, 4.7f, Charge);
                Spray(top, aim, 2, 35, 2.6f, Clot);
                return 2.05f;
            case 8:
                Spray(other, aim, 2, 26, 4.8f, Fragment);
                Spray(side, aim, 3, 12, 4.4f, Charge);
                Spray(top, aim, 2, 24, 3, Fragment);
                return 1.44f;
            case 9:
                Spray(top, aim, 3, 21, 4.4f, Fragment);
                Spray(side, aim, 1, 0, 3.2f, Clot);
                Spray(other, aim, 2, 14, 4.6f, Charge);
                return 1.63f;
            case 10:
                Spray(side, aim, 2, 24, 3.7f, Spark);
                Shock(aim, 90);
                return sign>0?.64f:1.76f;
            case 11:
                Shock(aim, sign*29);
                Spray(top, aim, 4, 20, 3.4f, Spark);
                return sign>0?.63f:1.54f;
            case 12:
                Spray(top, aim, 3, 19, 3.8f, Spark);
                Shock(aim, 0);
                if(sign>0) Shock(aim, 90, 1.1f);
                return 1.76f;
            case 13:
                Spray(top, aim, 3, 25, 3.6f, Spark);
                Shock(aim, sign*34);
                Spray(other, aim, 3, 16, 3.7f, Spark);
                return 1.52f;
            case 14:
                Spray(side, aim, 2, 24, 3.8f, Spark);
                Shock(aim, 90+sign*19);
                if(sign>0) Shock(aim, -sign*21, 1.08f);
                Spray(top, aim, 3, 24, 3, Spark);
                return 1.74f;
            case 15:
                Spray(side, aim, 1, 0, 3.1f, Shadow);
                Spray(top, aim, 2, 36, 3.2f, Shadow);
                return 2.1f;
            case 16:
                AimStick(top, aim, 0, .84f, true);
                Spray(side, aim, 2, 27, 2.85f, Shadow);
                return 1.95f;
            case 17:
                Spray(other, aim, 2, 30, 3.2f, Shadow);
                Spray(top, aim, 3, 32, 3, Shadow);
                return 2.15f;
            case 18:
                Spray(side, aim, 2, 32, 3.1f, Shadow);
                Spray(other, aim, 2, 37, 2.6f, Shadow);
                AimStick(top, aim, 0, .8f, true);
                return 1.7f;
            case 19:
                AimStick(top, aim, 0, .74f, true);
                Spray(top, aim, 2, 29, 3.3f, Shadow);
                Spray(side, aim, 2, 32, 3, Shadow);
                Spray(other, aim, 1, 0, 2.4f, Shadow);
                return 1.9f;
            case 20:
                Shock(aim, sign*35);
                Spray(other, aim, 1, 0, 4.8f, Charge);
                Spray(top, aim, 3, 22, 3.2f, Shadow);
                AddPool(aim);
                return 1.8f;
            case 21:
                Spray(other, aim, 3, 16, 4.6f, Charge);
                Spray(side, aim, 1, 0, 3, Clot);
                Spray(top, aim, 3, 21, 3.4f, Drop);
                return 1.77f;
            case 22:
                if(sign>0) Shock(aim, 90, 1.06f);
                Spray(top, aim, 3, 23, 3.9f, Spark);
                Shock(aim, sign*30);
                Spray(side, aim, 2, 25, 3.65f, Spark);
                return 1.48f;
            case 23:
                Spray(side, aim, 3, 19, 4.6f, Charge);
                LaunchOpeningCannon(area, other, aim, .94f);
                Spray(top, aim, 1, 0, 2.6f, Clot);
                return 1.86f;
            default:
                if(sign>0) Shock(aim, -sign*28, 1.03f);
                Spray(other, aim, 2, 29, 3.3f, Shadow);
                Shock(aim, sign*62);
                Spray(top, aim, 3, 20, 3.6f, Spark);
                Spray(side, aim, 1, 0, 3.4f, Charge);
                return 1.67f;
        }
    }


    private void LaunchOpeningCannon(Rect area, Vector2 origin, Vector2 target, float delay)
    {
        Vector2 direction = (target - origin).normalized;
        Begin(beams, origin, origin + direction * (area.size.magnitude * 2f), delay, .39f, .65f,
            cannonOrigin: origin);
    }

    private void AimStick(Vector2 origin, Vector2 target, float angle, float delay, bool showWarning = false)
    {
        Vector2 direction = target - origin;
        if (direction.sqrMagnitude < .001f) direction = Vector2.down;
        direction = Quaternion.Euler(0f, 0f, angle) * direction.normalized;
        float distance = HeartstormAttack.RayLength(combatArea, origin, direction);
        Launch(sticks, origin, origin + direction * distance, 5.5f, delay, .16f, showWarning);
    }

    private void Launch(AttackSlot[] pool, Vector2 from, Vector2 to, float speed, float delay, float width,
        bool showWarning = false)
    {
        Begin(pool, from, to, delay, Mathf.Max(.02f, Vector2.Distance(from, to) / speed), width, showWarning);
    }

    private void Begin(AttackSlot[] pool, Vector2 from, Vector2 to, float delay, float duration, float width,
        bool showWarning = false, Vector2? cannonOrigin = null)
    {
        bool isBeam = pool == strings || pool == beams;
        if (isBeam && !FitBeamSegment(ref from, ref to, width)) return;

        foreach (AttackSlot slot in pool)
        {
            if (slot.armed) continue;
            slot.from = from;
            slot.to = to;
            slot.age = 0f;
            slot.delay = delay;
            slot.duration = duration;
            slot.width = width;
            slot.armed = true;
            slot.hit = false;
            slot.isBeam = isBeam;
            slot.cannonOrigin = cannonOrigin;
            slot.showWarning = showWarning && delay > 0f && slot.warning != null && slot.warning.sprite != null;
            if (slot.warning != null)
            {
                if (slot.showWarning)
                {
                    FitWarning(slot.warning, from, to, isBeam);
                    TintWarning(slot, 0f);
                }
                slot.warning.gameObject.SetActive(slot.showWarning);
            }
            if (isBeam)
            {
                slot.beamColor = slot.visual.color;
                if (delay <= 0f) ShowBeam(slot);
            }
            return;
        }
    }

    private static void AnimateCannon(AttackSlot slot)
    {
        if (slot.cannon == null || !slot.cannonOrigin.HasValue) return;
        float anticipation = slot.age - slot.delay + .46f;
        if (anticipation < 0f) return;
        if (!slot.cannon.gameObject.activeSelf) slot.cannon.gameObject.SetActive(true);
        float enter = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(anticipation / .23f));
        float retire = Mathf.Clamp01((slot.age - slot.delay - BeamIgnition - slot.duration) / BeamFade);
        Vector2 direction = (slot.to - slot.from).normalized;
        Vector2 center = slot.cannonOrigin.Value - direction * Mathf.Lerp(1.18f, .35f, enter);
        float recoil = Mathf.Max(0f, 1f - Mathf.Abs(slot.age - slot.delay - .07f) / .07f) * .16f;
        var cannonTransform = slot.cannon.transform;
        cannonTransform.localScale = Vector3.one * Mathf.Lerp(2.35f, 3.2f, enter) * Mathf.Lerp(1f, .75f, retire);
        slot.cannon.color = Color.Lerp(new Color(1f, .56f, .79f, enter), Color.white, enter * (1f - retire));
        var color = slot.cannon.color;
        color.a = enter * (1f - retire);
        slot.cannon.color = color;
        Place(cannonTransform, center - direction * recoil, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private static void FitWarning(SpriteRenderer warning, Vector2 from, Vector2 to, bool beam)
    {
        const float tileScale = 3f;
        Vector2 direction = to - from;
        warning.drawMode = SpriteDrawMode.Tiled;
        warning.tileMode = SpriteTileMode.Continuous;
        warning.transform.localScale = new Vector3(tileScale, beam ? 2.1f : 1.15f, 1f);
        warning.size = new Vector2(direction.magnitude / tileScale, warning.sprite.bounds.size.y);
        Place(warning.transform, (from + to) * .5f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg);
    }

    private static void TintWarning(AttackSlot slot, float progress)
    {
        Color color = Color.Lerp(WarningStart, WarningEnd, Mathf.SmoothStep(0f, 1f, progress));
        if (!slot.isBeam) color.a *= .48f;
        slot.warning.color = color;
    }

    private static void ShowBeam(AttackSlot slot)
    {
        UpdateBeamVisual(slot);
        slot.visual.gameObject.SetActive(true);
        if (slot.visual.TryGetComponent<Animator>(out var animation))
        {
            animation.Rebind();
            animation.Update(0f);
        }
    }

    private void TrackWarning(AttackSlot slot, Vector2 target)
    {
        Vector2 from = slot.from, to = slot.to;
        if (slot.cannonOrigin.HasValue)
        {
            from = slot.cannonOrigin.Value;
            if ((target - from).sqrMagnitude < .01f) return;
            to = from + (target - from).normalized * (combatArea.size.magnitude * 2f);
        }
        else if (slot.isBeam)
        {
            Vector2 axis = (to - from).normalized * combatArea.size.magnitude;
            from = target - axis;
            to = target + axis;
        }
        else
        {
            if ((target - from).sqrMagnitude < .01f) return;
            Vector2 axis = (target - from).normalized;
            float distance = HeartstormAttack.RayLength(combatArea, from, axis);
            to = from + axis * distance;
            slot.duration = distance / 5.5f;
        }
        if (slot.isBeam && !FitBeamSegment(ref from, ref to, slot.width)) return;
        slot.from = from;
        slot.to = to;
        if (slot.showWarning) FitWarning(slot.warning, from, to, slot.isBeam);
    }

    private void TickSlots(AttackSlot[] pool, float dt, bool playerShot = false)
    {
        foreach (AttackSlot slot in pool)
        {
            if (!slot.armed) continue;
            float previous = slot.age;
            slot.age += dt;
            if (!playerShot && trackingAttacks && slot.age < slot.delay - aimLockSeconds)
                TrackWarning(slot, heart.transform.position);
            AnimateCannon(slot);
            if (slot.age < slot.delay)
            {
                if (slot.showWarning) TintWarning(slot, slot.age / slot.delay);
                continue;
            }
            if (slot.showWarning)
            {
                slot.warning.gameObject.SetActive(false);
                slot.showWarning = false;
            }

            Vector2 from = slot.from, to = slot.to;
            if (!slot.isBeam)
            {
                from = Vector2.Lerp(slot.from, slot.to, (previous - slot.delay) / slot.duration);
                to = Vector2.Lerp(slot.from, slot.to, (slot.age - slot.delay) / slot.duration);
                Vector2 direction = slot.to - slot.from;
                float angle = pool == blackHearts ? 0f : Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
                Place(slot.visual.transform, to, angle);
                if (!slot.visual.gameObject.activeSelf) slot.visual.gameObject.SetActive(true);
            }
            else if (!slot.visual.gameObject.activeSelf)
            {
                ShowBeam(slot);
                bool heavy = !slot.cannonOrigin.HasValue && slot.delay >= FinalCurtainBeamDelay;
                PlayBeamImpact(heavy);
                PoseBoss(heavy ? .24f : .16f, heavy ? -12f : -8f,
                    new Vector2(.93f, heavy ? 1.17f : 1.11f), .07f, .36f);
            }

            // The beam is already visible while it ignites, giving the player time to dash clear.
            float liveAge = slot.age - slot.delay - (slot.isBeam ? BeamIgnition : 0f);
            bool attackLive = slot.visual.gameObject.activeInHierarchy &&
                (!slot.isBeam || (liveAge >= 0f && liveAge < slot.duration));

            if (playerShot && BlockedByClot(from, to))
            {
                ResetSlot(slot);
                continue;
            }
            Vector2 target = playerShot ? boss.transform.position : heart.transform.position;
            float radius = playerShot ? bossRadius : heartRadius + slot.width * .5f;
            if ((playerShot || attackLive) && !slot.hit && SegmentDistanceSquared(target, from, to) <= radius * radius)
            {
                if (playerShot)
                {
                    if (health <= 0) return;
                    health--;
                    if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(5);
                    ResetSlot(slot);
                }
                else if (dash <= 0f && invulnerable <= 0f && heart.RemainingLives > 0)
                {
                    slot.hit = true;
                    Hurt();
                }
            }
            if (slot.armed && liveAge >= slot.duration + (slot.isBeam ? BeamFade : 0f)) ResetSlot(slot);
        }
    }

    private static float SegmentDistanceSquared(Vector2 point, Vector2 from, Vector2 to)
    {
        Vector2 segment = to - from;
        float fraction = Mathf.Clamp01(Vector2.Dot(point - from, segment) / Mathf.Max(.00001f, segment.sqrMagnitude));
        return (point - Vector2.Lerp(from, to, fraction)).sqrMagnitude;
    }

    private bool FitBeamSegment(ref Vector2 from, ref Vector2 to, float width)
    {
        Vector2 segment = to - from;
        if (segment.sqrMagnitude < .000001f) return false;

        // Keep both edges of the rotated sprite inside the frame.
        Vector2 axis = segment.normalized;
        Vector2 inset = new Vector2(Mathf.Abs(axis.y), Mathf.Abs(axis.x)) * (width * .5f);
        Rect area = combatArea;
        if (trackingAttacks) inset = Vector2.zero;
        Vector2 min = area.min + inset, max = area.max - inset;
        if (min.x >= max.x || min.y >= max.y) return false;

        float enter = 0f, exit = 1f;
        if (!ClipBeamAxis(from.x, segment.x, min.x, max.x, ref enter, ref exit) ||
            !ClipBeamAxis(from.y, segment.y, min.y, max.y, ref enter, ref exit)) return false;

        to = from + segment * exit;
        from += segment * enter;
        return true;
    }

    private static bool ClipBeamAxis(float start, float delta, float min, float max,
        ref float enter, ref float exit)
    {
        if (Mathf.Abs(delta) < .00001f) return start >= min && start <= max;
        float a = (min - start) / delta;
        float b = (max - start) / delta;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        exit = Mathf.Min(exit, Mathf.Max(a, b));
        return enter < exit;
    }

    private void LateUpdate()
    {
        // Each Aseprite frame may have a different pivot or size.
        FitActiveBeams(strings);
        FitActiveBeams(beams);
    }

    private static void FitActiveBeams(AttackSlot[] pool)
    {
        if (pool == null) return;
        foreach (AttackSlot slot in pool)
            if (slot != null && slot.armed && slot.visual != null && slot.visual.gameObject.activeInHierarchy)
                UpdateBeamVisual(slot);
    }

    private static void UpdateBeamVisual(AttackSlot slot)
    {
        float beamAge = slot.age - slot.delay;
        float ignition = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(beamAge / BeamIgnition));
        float fade = Mathf.Clamp01((beamAge - BeamIgnition - slot.duration) / BeamFade);
        float width = slot.width * Mathf.Lerp(.78f, 1f, ignition) * Mathf.Lerp(1f, .55f, fade);
        Color color = slot.beamColor;
        color.a *= Mathf.Lerp(.8f, 1f, ignition) * (1f - fade);
        slot.visual.color = color;
        FitLine(slot.visual, slot.from, slot.to, width);
    }

    private static void FitLine(SpriteRenderer visual, Vector2 from, Vector2 to, float width)
    {
        if (visual.sprite == null) return;
        Bounds sprite = visual.sprite.bounds;
        Vector2 direction = to - from;
        float length = direction.magnitude;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg - 90f;
        Vector3 scale = new Vector3(width / sprite.size.x, length / sprite.size.y, 1f);
        visual.transform.localScale = scale;
        Vector2 offset = Quaternion.Euler(0f, 0f, angle) * Vector3.Scale(sprite.center, scale);
        Place(visual.transform, (from + to) * .5f - offset, angle);
    }

    private static void Place(Transform visual, Vector2 position, float angle) =>
        visual.SetPositionAndRotation(new Vector3(position.x, position.y, visual.position.z), Quaternion.Euler(0f, 0f, angle));

    private static void ResetSlot(AttackSlot slot)
    {
        slot.armed = false;
        if (slot.isBeam) slot.visual.color = slot.beamColor;
        slot.isBeam = false;
        slot.showWarning = false;
        slot.cannonOrigin = null;
        if (slot.cannon != null) slot.cannon.gameObject.SetActive(false);
        slot.visual.gameObject.SetActive(false);
        if (slot.warning != null) slot.warning.gameObject.SetActive(false);
    }

    private static void ResetSlots(AttackSlot[] pool)
    {
        if (pool == null) return;
        foreach (AttackSlot slot in pool)
            if (slot != null && slot.visual != null) ResetSlot(slot);
    }

    private void ClearAttacks()
    {
        ResetSlots(strings);
        ResetSlots(sticks);
        ResetSlots(blackHearts);
        ResetSlots(beams);
    }

    private void ResetPose()
    {
        bossPose?.Kill();
        bossPose = null;
        cameraShake?.Kill();
        cameraShake = null;
        if (hasBossHome && boss != null)
        {
            boss.transform.localPosition = bossHome;
            boss.transform.localRotation = bossHomeRotation;
            boss.transform.localScale = bossHomeScale;
            boss.color = initialTint;
            if (gameplayCamera != null) gameplayCamera.transform.localPosition = cameraHome;
        }
        hasBossHome = false;
    }

    private void Finish()
    {
        CloseBossIntro();
        CloseTaunt();
        ClearEffects();
        ResetPose();
        ClearAttacks();
        ResetSlots(shots);
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (arena != null) arena.SetActive(false);
        if (arenaFrame != null && frameWasEnabled.HasValue)
            arenaFrame.enabled = frameWasEnabled.Value;
        frameWasEnabled = null;
        if (hud != null) hud.SetActive(false);
    }

    private void OnDisable() => Finish();
}
