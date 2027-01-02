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
    [SerializeField] private AudioSource impactSource = null;

    [Header("Player and arena")]
    [Min(.05f)] public float gunCooldown = .25f;
    private float nextShotTime;
    private SpriteRenderer playerArt;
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
        foreach (Sprite frame in divideFrames)
        {
            if (frame == null) continue;
            Destroy(frame.texture);
            Destroy(frame);
        }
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

    private HeartLab lab;

    public bool Completed { get; private set; }

    public IEnumerator Play()
    {
        Completed = false;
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
        lab = new HeartLab(heart, bossName.font, gameplayCamera);
        EquipGun();
        backdrop = BossArenaBackdrop.Create(gameplayCamera);

        for (int i = 0; i < lineup.Length && heart.RemainingLives > 0; i++)
        {
            MusicIndex = i + 1;
            backdrop.Show(i);
            hud.SetActive(false);
            yield return lab.Shop(lineup[i], i);
            yield return ShowBossIntro(lineup[i], i);
            yield return Fight(lineup[i], i);
            ResetPose();
            lineup[i].SelectWave(-1);
            lineup[i].gameObject.SetActive(false);
            if (heart.RemainingLives > 0)
            {
                // Final victory is independent of the optional cutscene.
                Completed = i == lineup.Length - 1;
                var story = FindAnyObjectByType<HeartStory>();
                if (story && story.isActiveAndEnabled) yield return story.AfterVictory(i);
            }
        }
        Finish();
    }

    // Zero selects gameplay. Bosses use their one-based encounter number.
    public int MusicIndex { get; private set; }
    private BossArenaBackdrop backdrop;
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

    // The Clogger interleaves one Golden Divide with each normal attack pattern.
    private static readonly float[] DivideWarnings = { 2.5f, 1.9f, 1.7f, 1.55f, 1.45f };
    private static readonly float[] DivideDurations = { 1.35f, 1.5f, 1.7f, 1.85f, 2f };
    private static readonly float[] DivideDrift = { 0f, 0f, .095f, .155f, .21f };
    private const int DivideSteps = 5;
    private readonly Sprite[] divideFrames = new Sprite[DivideSteps + 1];
    private readonly Sprite[] originalWalls = new Sprite[2];
    private SpriteRenderer dividePlayer;
    private int originalPlayerOrder;
    private bool dividing;

    // The two existing Plaque walls share these runtime frames. Each successive
    // frame widens the narrow shafts until they merge into solid, dark amber.
    private void PrepareDivideFrames()
    {
        if (divideFrames[0] != null) return;
        const int width = 512, height = 64;
        var pixels = new Color32[width * height];
        for (int stage = 0; stage <= DivideSteps; stage++)
        {
            float fill = stage / (float)DivideSteps;
            bool solid = stage == DivideSteps;
            for (int x = 0; x < width; x++)
            {
                int band = x / 16;
                float distance = Mathf.Abs((x % 16) - 7.5f);
                float intensity = .5f + .5f * Mathf.Sin(band * 7.37f);
                bool shaft = distance <= 1f + fill * 7f;
                Color body = Color.Lerp(new Color(1f, .69f, .12f), new Color(.30f, .066f, .025f), fill);
                for (int y = 0; y < height; y++)
                {
                    Color c = body;
                    c.a = shaft ? .22f + fill * .74f : .045f + fill * .25f;
                    if (distance < 1f && (solid || stage > 0))
                    {
                        float light = ((y + band * 13) % height) / (float)height;
                        c = Color.Lerp(c, Amber, (.23f + .58f * light) * intensity);
                    }
                    if (x < 9) c = Color.Lerp(c, Amber, (9 - x) / 9f);
                    if (x < 2) c = new Color(1f, .96f, .65f, solid || y % 6 < 4 ? 1f : .18f);
                    pixels[y * width + x] = c;
                }
            }
            var texture = new Texture2D(width, height, TextureFormat.RGBA32, false)
            {
                name = "Golden Divide " + stage, wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            texture.SetPixels32(pixels);
            texture.Apply(false, true);
            divideFrames[stage] = Sprite.Create(texture, new Rect(0, 0, width, height),
                new Vector2(.5f, .5f), 64f, 0, SpriteMeshType.FullRect);
        }
    }

    private void DrawDivide(Rect area, float center, float slope, float halfGap, int stage, float alpha)
    {
        // Rotating both vertical edges by the same angle gives x = center + slope * (y - midY).
        float angle = -Mathf.Atan(slope);
        Vector2 normal = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle));
        float span = area.size.magnitude * 1.25f;
        for (int i = 0; i < 2; i++)
        {
            float sign = i == 0 ? -1f : 1f;
            SpriteRenderer wall = walls[i];
            wall.sprite = divideFrames[stage];
            wall.flipX = i == 0;
            Vector2 edge = new Vector2(center + sign * halfGap, area.center.y);
            Vector2 size = wall.sprite.bounds.size;
            wall.transform.localScale = new Vector3(span / size.x, 2f * span / size.y, 1f);
            Place(wall.transform, edge + normal * (sign * span * .5f), angle * Mathf.Rad2Deg);
            wall.color = new Color(1f, 1f, 1f, alpha);
            if (!wall.gameObject.activeSelf) wall.gameObject.SetActive(true);
        }
    }

    private IEnumerator GoldenDivide(int wave)
    {
        CloseTaunt();
        ClearEffects();
        ResetSlots(shots);
        PrepareDivideFrames();
        for (int i = 0; i < 2; i++) originalWalls[i] = walls[i].sprite;
        dividePlayer = heart.GetComponent<SpriteRenderer>();
        if (dividePlayer != null)
        {
            originalPlayerOrder = dividePlayer.sortingOrder;
            dividePlayer.sortingOrder = Mathf.Max(originalPlayerOrder, walls[0].sortingOrder + 1);
        }
        dividing = true;
        dash = 0f;
        mouseActive = false;
        float warning = DivideWarnings[wave], duration = DivideDurations[wave];
        float side = heart.transform.position.x >= PlayArea().center.x ? -1f : 1f;
        float start = wave == 0 ? 0f : side * Random.Range(.17f, .245f);
        float tilt = wave == 0 ? -.095f : side * (.08f + wave * .012f);
        bool fired = false, used = false, hit = false;
        const float flight = .19f, fade = .28f;
        float travel = flight, sourceX = 0f, time = 0f;
        int lastStep = -1;
        PoseBoss(.22f, -7f, new Vector2(1.09f, .91f), .16f, .36f);
        try
        {
            while (heart.RemainingLives > 0 && time < warning + duration + fade)
            {
                float dt = Time.deltaTime;
                if (dt <= 0f) { yield return null; continue; }
                time += dt;
                Rect area = combatArea = PlayArea();
                float liveTime = time - warning;
                bool live = liveTime >= 0f && liveTime < duration;
                float drift = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(liveTime / duration));
                float center = area.center.x + area.width * (start - side * DivideDrift[wave] * drift);
                float slope = -tilt * area.width / area.height;
                float halfGap = Mathf.Max(heartRadius * 2.5f, area.width * (.10f - .009f * wave));
                int stage = Mathf.Clamp(Mathf.FloorToInt(time / warning * DivideSteps), 0, DivideSteps);
                float alpha = 1f - Mathf.Clamp01((liveTime - duration) / fade);
                DrawDivide(area, center, slope, halfGap, stage, alpha);
                if (stage != lastStep && stage < DivideSteps)
                {
                    lastStep = stage;
                    if (stage == 0 || stage == DivideSteps - 1) PrototypeAudio.Play(PrototypeAudio.Cue.Charge);
                    actText.text = $"GOLDEN DIVIDE   {DivideSteps - stage}";
                }
                if (live && !fired)
                {
                    fired = true;
                    PlayBeamImpact(true);
                    actText.text = wave < 2 ? "STAY IN THE GAP" : "FOLLOW THE GAP";
                }
                if (liveTime >= duration) actText.text = string.Empty;

                cooldown = Mathf.Max(0f, cooldown - dt);
                invulnerable = Mathf.Max(0f, invulnerable - dt);
                Vector2 position = heart.transform.position;
                if (!used && liveTime < duration &&
                    (Input.GetKeyDown(KeyCode.LeftAlt) || Input.GetKeyDown(KeyCode.RightAlt) ||
                     Input.GetKeyDown(KeyCode.Space)))
                {
                    used = true;
                    travel = 0f;
                    sourceX = position.x;
                    PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
                }
                if (travel < flight)
                {
                    travel = Mathf.Min(flight, travel + dt);
                    float target = center + slope * (position.y - area.center.y);
                    position.x = Mathf.SmoothStep(sourceX, target, travel / flight);
                    // Stay in the gap until the player moves the pointer again.
                    pointer = Input.mousePosition;
                    mouseActive = false;
                }
                else
                {
                    Vector2 move = MovementStep(position, area, moveSpeed * lab.Funds.Speed * dt);
                    if (move.sqrMagnitude > 0f) heading = move.normalized;
                    position += move;
                }
                position = LimitBossMovement(heart.transform.position, position, area);
                lab.Tick(gameplayCamera, heart.transform.position, position);
                SetHeartPosition(position);
                dashText.text = used || liveTime >= duration ? "MOUSE / ARROWS · MOVE" : "ALT · DASH TO GAP     MOUSE / ARROWS · MOVE";
                float gapX = center + slope * (position.y - area.center.y);
                float clearance = halfGap - Mathf.Abs(position.x - gapX);
                if (live && !hit && travel >= flight && invulnerable <= 0f &&
                    clearance < heartRadius * Mathf.Sqrt(1f + slope * slope))
                {
                    hit = true;
                    Hurt();
                }
                TickTaunt(dt);
                yield return null;
            }
        }
        finally { EndDivide(); }
    }

    private void EndDivide()
    {
        if (!dividing) return;
        dividing = false;
        if (dividePlayer != null) dividePlayer.sortingOrder = originalPlayerOrder;
        for (int i = 0; i < 2; i++)
        {
            if (walls[i] == null) continue;
            walls[i].gameObject.SetActive(false);
            walls[i].sprite = originalWalls[i];
            walls[i].flipX = false;
            walls[i].color = Color.white;
            walls[i].transform.localScale = Vector3.one;
            walls[i].transform.localRotation = Quaternion.identity;
            walls[i].transform.localPosition = Vector3.zero;
        }
        if (actText != null) actText.text = string.Empty;
        mouseActive = false;
        pointer = Input.mousePosition;
    }

    private IEnumerator Fight(HeartBoss entry, int index)
    {
        current = entry;
        // Keep player movement and manual firing consistent across all five encounters.
        recoveryTime = index switch { 0 => 1.5f, 1 => 1.2f, 2 => 1.05f, 3 => .95f, _ => .8f };
        hitIndex = 0;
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
        playerArt = heart.GetComponent<SpriteRenderer>();
        nextShotTime = 0f;
        trackingAttacks = index >= 1;

        for (int i = 0; i < entry.waves.Length; i++)
        {
            HeartBossWave wave = entry.waves[i];
            entry.SelectWave(i);
            volley = 0;
            health = wave.Health;
            lab.BeginWave(PlayArea());
            BeginWaveGauge(i);
            RectTransform liveFill = healthSegments[healthSegments.Length - 1 - i].rectTransform;
            int pattern = (int)wave.attack;
            elapsed = 0f;
            actText.text = string.Empty;
            if (index > 0) BeginEncounterWave(index, i, wave);
            PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
            PoseBoss(.14f, i == 4 ? -8f : -4f, new Vector2(.94f, 1.09f), .18f, .38f);
            if (!string.IsNullOrEmpty(wave.taunt))
                ShowTaunt(new[] { wave.taunt }, speechHold);
            // Keep player input live, but wait for the new boss to finish speaking.
            bool introducing = index > 0 && i == 0 && tauntPages != null;
            hitReady = Time.time + .6f;
            float nextAttack = wave.firstAttackDelay;
            bool dividePending = index == 0;
            while (health > 0 && heart.RemainingLives > 0)
            {
                float dt = Time.deltaTime;
                if (dt <= 0f) { yield return null; continue; }
                // Pause the volley clock for the special, then resume the same pattern.
                if (dividePending && volley > 0 && (health <= wave.Health / 2 || elapsed >= 6f))
                {
                    dividePending = false;
                    HideGun();
                    yield return GoldenDivide(i);
                    nextAttack = Mathf.Max(nextAttack, .65f);
                    continue;
                }
                TickTaunt(dt);
                Rect activeArea = combatArea = PlayArea();
                Vector2 beforeMove = heart.transform.position;
                MoveHeart(dt, activeArea);
                lab.Tick(gameplayCamera, beforeMove, heart.transform.position);
                TickGun(dt);
                UpdateCombatHints();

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
                if (index > 0)
                {
                    TickEncounter(dt, activeArea, wave);
                    yield return null;
                    continue;
                }
                float enemyDelta = dt * Mathf.Clamp(wave.tempo, .7f, 1.25f);
                TickBiology(enemyDelta, activeArea);
                if (heart.RemainingLives <= 0) break;
                nextAttack -= enemyDelta;
                if (nextAttack <= 0f) nextAttack = StartPattern(pattern, activeArea);
                TickSlots(strings, enemyDelta);
                TickSlots(sticks, enemyDelta);
                TickSlots(blackHearts, enemyDelta);
                TickSlots(beams, enemyDelta);
                yield return null;
            }

            lab.EndWave(health <= 0 && heart.RemainingLives > 0);
            actText.text = string.Empty;
            ClearAttacks();
            CloseTaunt();
            ClearEffects();
            ResetSlots(shots);
            if (heart.RemainingLives <= 0) { HideGun(); yield break; }
            yield return null;
        }

        HideGun();
        if (index == lineup.Length - 1) yield return LastBeat();
        if (heart.RemainingLives <= 0) yield break;
        if (ScoreManager.Instance) ScoreManager.Instance.AddScore(ScoreManager.BossVictory(index));
        yield return Defeat();
    }

    // Bosses 2–5 share the wave gauge, manual shots, movement and hit recovery.
    // The hazard clock uses real gameplay seconds so dash windows stay consistent.
    private enum Hazard { Gate, Column, Row, Echo, Mine, Ring }
    private struct WarningZone
    {
        public Hazard kind;
        public Vector2 point;
        public float age, delay, duration, radius;
        public int beat;
    }

    private readonly System.Collections.Generic.List<WarningZone> zones = new(12);
    private readonly float[] turnRate = new float[CellCapacity];
    private int phase, sequence, waveNumber, encounter, lineCount, artCount, labelCount;
    private int lastStrikeFrame = -1;
    private float phaseAge, nextVolley, tempo;
    private bool specialUsed;
    private Vector2 airStart;
    private Sprite arcArt, redArt, bubbleArt;
    private readonly System.Collections.Generic.List<LineRenderer> strokes = new();
    private readonly System.Collections.Generic.List<SpriteRenderer> marks = new();
    private readonly System.Collections.Generic.List<TextMeshPro> numbers = new();
    private static readonly string[] Patterns = {
        "SPIRAL SPILL", "CLOT BLOOM", "LIVE WIRES", "ECHO STRIKES",
        "OXYGEN MINES", "CROSSWINDS", "TWIN SUNS", "HEART SEEKER"
    };
    private static readonly string[] Specials = {
        "BLOOD RUSH   /   MOVE THROUGH THE GAPS",
        "PULSE STORM   /   DODGE DIAGONALLY",
        "OXYGEN DEBT   /   STAY IN THE BUBBLE",
        "FLATLINE   /   DASH THROUGH THE RINGS"
    };
    private static readonly Color Hot = new Color(1f,.39f,.16f);
    private static Color Fade(Color c,float a) { c.a = a; return c; }

    private void BeginEncounterWave(int index, int wave, HeartBossWave data)
    {
        encounter = index;
        waveNumber = wave;
        specialUsed = false;
        // Bosses 2-5 fire more often, without shortening individual attack warnings.
        float pressure = 1.06f + .04f * index;
        tempo = Mathf.Clamp(data.tempo,.7f,1.25f) * (1f + wave*.035f) * pressure;
        if (!arcArt)
        {
            arcArt = Resources.Load<Sprite>("BossArenas/Arc");
            redArt = Resources.Load<Sprite>("BossArenas/RedCell");
            bubbleArt = Resources.Load<Sprite>("BossArenas/Oxygen");
        }
        SwitchPhase(wave % 2);
        nextVolley = Mathf.Max(.2f, data.firstAttackDelay);
    }

    private void SwitchPhase(int value)
    {
        phase = value;
        phaseAge = 0f;
        sequence = 0;
        nextVolley = .18f;
        if (phase == 2)
        {
            specialUsed = true;
            ClearEffects();
            CloseTaunt();
            cooldown = 0f;
            airStart = heart.transform.position;
            nextFan = encounter == 3 ? AirGrace : .24f;
            PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
            PoseBoss(.24f,-10f,new Vector2(.86f,1.17f),.12f,.44f);
            actText.text = Specials[encounter-1];
        }
        else
        {
            actText.text = Patterns[(encounter-1)*2+phase];
        }
    }

    private void QueueZone(Hazard kind, Vector2 point, float delay, float duration, float radius, int beat=0)
    {
        if (kind == Hazard.Gate || kind == Hazard.Column || (kind == Hazard.Row && phase != 2) || kind == Hazard.Ring)
            PrototypeAudio.Play(PrototypeAudio.Cue.Charge);
        zones.Add(new WarningZone {kind=kind,point=point,delay=delay,duration=duration,radius=radius,beat=beat});
    }

    private void TickEncounter(float dt, Rect area, HeartBossWave wave)
    {
        if (!specialUsed && elapsed > .45f && (health <= wave.Health/2 || elapsed >= 7f))
            SwitchPhase(2);
        else if (phase != 2 && (phaseAge >= 3.5f || (!specialUsed && phase == waveNumber%2 &&
                 health <= wave.Health*.75f && phaseAge >= .65f)))
            SwitchPhase(1-phase);
        phaseAge += dt;
        if (phaseAge >= (phase == 2 ? 1.5f : 1.05f) && actText.text.Length != 0)
            actText.text = string.Empty;
        nextVolley -= dt;
        if (phase == 2)
        {
            if (encounter == 2 || encounter == 3)
            {
                TickSpecialFan(dt, area);
                TickBiology(dt, area); // Advances elapsed once, including during a special.
            }
            else elapsed += dt;
            TickSpecial(area);
        }
        else
        {
            if (nextVolley <= 0f)
            {
                nextVolley = LaunchPattern(area,sequence++) / tempo;
                if (sequence%3==1)
                    PoseBoss(.09f,sequence%2==0 ? 5f : -5f,new Vector2(1.06f,.95f),.1f,.25f);
            }
            TickBiology(dt,area);
        }
        RenderZones(dt,area);
    }

    private float LaunchPattern(Rect area,int i)
    {
        Vector2 player = heart.transform.position;
        Vector2 top = new Vector2(boss.transform.position.x,area.yMax-.2f);
        if (Vector2.Distance(top,player)<1.5f)
            top.x = area.center.x + (player.x < area.center.x ? .32f : -.32f)*area.width;
        float velocityScale = 1.04f + .025f * encounter;
        float speed = (3.7f + .19f*waveNumber) * velocityScale;
        bool left = i%2==0;
        switch ((encounter-1)*2+phase)
        {
            case 0: // A rotating trident with curved trajectories.
                float a = i*.69f + waveNumber;
                for(int j=-1;j<=1;j++)
                    Emit(top,Quaternion.Euler(0,0,54f*Mathf.Sin(a)+j*19f)*Vector2.down*speed,
                         Fragment,19f*Mathf.Cos(a));
                return .34f;
            case 1: // Two shots can break a clot before it bursts.
                Spray(top,player,1,0,(2.45f+.12f*waveNumber)*velocityScale,Clot);
                return 1.22f;
            case 2:
                QueueZone(left?Hazard.Column:Hazard.Row,player,.88f,.26f,.58f);
                if(i%2==1) Spray(top,player,5,18f,speed,Spark);
                return .91f;
            case 3:
                QueueZone(Hazard.Echo,player,.96f,.26f,1.02f);
                if(!left) QueueZone(Hazard.Echo,new Vector2(2*area.center.x-player.x,player.y),1.31f,.26f,1.02f);
                return .57f;
            case 4:
                QueueZone(Hazard.Mine,player,1.05f,2.6f,.87f);
                for(int j=-1;j<=1;j++)
                    Emit(top,Quaternion.Euler(0,0,j*24f)*(player-top).normalized*(2.65f*velocityScale),Shadow,17f);
                return 1.19f;
            case 5:
                for(int j=0;j<6;j++)
                {
                    Vector2 spawn = new Vector2(left?area.xMin:area.xMax,
                        area.yMin+area.height*(j+.5f+.31f*Mathf.Sin(i+waveNumber))/6f);
                    Emit(spawn,(left?Vector2.right:Vector2.left)*speed,Shadow,5f*Mathf.Sin(i+j));
                }
                return 1.1f;
            case 6:
                for(int side=-1;side<=1;side+=2)
                {
                    Vector2 origin = area.center + new Vector2(area.width*.31f*side,area.height*.38f);
                    // Lock aim at launch so a sidestep can dodge the converging fans.
                    if (Vector2.Distance(origin,player)<1.5f)
                        origin.y=area.yMin+area.height*.12f;
                    Spray(origin,player,3,15f,speed*1.15f,Fragment);
                    float flank=side*(left ? 30f : -30f);
                    Emit(origin,Quaternion.Euler(0,0,flank)*(player-origin).normalized*speed,Fragment);
                }
                return .67f;
            default:
                QueueZone(Hazard.Echo,player,1.13f,.26f,1.28f);
                Spray(top,player,3,22f,speed*1.17f,Charge);
                return 1.02f;
        }
    }

    private const float AirGrace = 1.65f, AirDuration = 8.8f;

    [Header("Arrhythmia / Four-pulse loop")]
    [Range(.34f,.7f)] public float pulseWarning = .46f;
    [Range(.09f,.25f)] public float pulseFlash = .14f;
    [Range(.3f,2f)] public float pulseRest = .85f;
    [Header("Ischemia / Oxygen Debt")]
    [Range(.52f,.9f)] public float finalBubbleScale = .66f;

    private const int PulseHeart = 6;
    private float nextFan;

    private void TickSpecialFan(float dt, Rect area)
    {
        nextFan -= dt;
        if (nextFan > 0f || (encounter == 3 && phaseAge > AirDuration - .8f)) return;
        Vector2 player = heart.transform.position;
        Vector2 top = new Vector2(boss.transform.position.x, area.yMax - .2f);
        if (Vector2.Distance(top, player) < 1.65f)
            top.x = area.center.x + (player.x < area.center.x ? .32f : -.32f) * area.width;
        Spray(top, player, 3, 24f, 3.7f + .19f * waveNumber, encounter == 3 ? Shadow : PulseHeart);
        nextFan = (encounter == 2 ? 1.62f : 1.44f) / tempo;
    }

    private void TickSpecial(Rect area)
    {
        // Arrhythmia repeats until this wave ends. Lock both axes to one snapshot.
        if (encounter == 2)
        {
            if (nextVolley > 0f || zones.Count != 0) return;
            Vector2 aim = heart.transform.position;
            int beat = sequence++ % 4 + 1;
            float warning = Mathf.Max(.34f,pulseWarning - waveNumber*.015f);
            QueueZone(Hazard.Column,aim,warning,pulseFlash,.46f,beat);
            QueueZone(Hazard.Row,aim,warning,pulseFlash,.46f);
            nextVolley = warning + pulseFlash + (beat == 4 ? pulseRest : .12f);
            return;
        }
        int count = encounter switch { 1=>4+waveNumber/2, 3=>0, _=>3+waveNumber/3 };
        if (sequence<count && nextVolley<=0f)
        {
            int i=sequence++;
            switch(encounter)
            {
                case 1:
                    float x=area.center.x+area.width*.255f*Mathf.Sin(i*2.1f+waveNumber);
                    // Preserve the third-wave burst and the full second of warning.
                    float rushSpeed = waveNumber == 2 ? 1.22f : 1.09f;
                    QueueZone(Hazard.Gate,new Vector2(x,0),1f,2.1f / rushSpeed,Mathf.Min(area.width*.15f,1.66f-.08f*waveNumber));
                    nextVolley=(1.52f-.045f*waveNumber) / rushSpeed;
                    break;
                case 4:
                    Vector2 target=heart.transform.position;
                    target.x=Mathf.Clamp(target.x,area.xMin+area.width*.18f,area.xMax-area.width*.18f);
                    target.y=Mathf.Clamp(target.y,area.yMin+area.height*.22f,area.yMax-area.height*.22f);
                    QueueZone(Hazard.Ring,target,.91f,1.65f,area.height*1.09f);
                    nextVolley=Mathf.Max(dashCooldown+.18f,2.42f-.04f*waveNumber);
                    break;
            }
        }
        if (encounter==3 ? phaseAge>=AirDuration : sequence>=count && zones.Count==0)
        {
            ClearEffects();
            SwitchPhase(1-waveNumber%2);
            nextVolley=.64f;
        }
    }

    // Reuse scene materials and imported sprites. No per-frame asset creation.
    private void ResetWarnings()
    {
        zones.Clear();
        foreach (var l in strokes) if(l) l.enabled=false;
        foreach (var m in marks) if(m) m.enabled=false;
        foreach (var n in numbers) if(n) n.enabled=false;
    }

    private LineRenderer Stroke(int points,float width,Color tint,bool loop=false)
    {
        if(lineCount==strokes.Count)
        {
            var obj=new GameObject("Attack boundary");
            obj.transform.SetParent(arena.transform,false);
            var l=obj.AddComponent<LineRenderer>();
            l.sharedMaterial=oxygenRing.sharedMaterial;
            l.sortingOrder=9;
            l.useWorldSpace=true;
            l.textureMode=LineTextureMode.Stretch;
            strokes.Add(l);
        }
        var line=strokes[lineCount++];
        line.enabled=true;
        line.loop=loop;
        line.positionCount=points;
        line.startWidth=line.endWidth=width;
        line.startColor=line.endColor=tint;
        return line;
    }

    private void Bar(Vector2 from,Vector2 to,float width,Color tint)
    {
        var line=Stroke(2,width,tint);
        line.SetPosition(0,from);
        line.SetPosition(1,to);
    }

    private const int CircleSteps = 80;
    private static readonly Vector2[] CircleDirections = BuildCircleDirections();
    private readonly Vector3[] circlePoints = new Vector3[CircleSteps];

    private static Vector2[] BuildCircleDirections()
    {
        var directions = new Vector2[CircleSteps];
        for (int i=0; i<CircleSteps; i++)
        {
            float angle=i*(Mathf.PI*2f/CircleSteps);
            directions[i]=new Vector2(Mathf.Cos(angle),Mathf.Sin(angle));
        }
        return directions;
    }

    private void CircleAt(Vector2 at,float radius,float width,Color tint)
    {
        if(radius<.025f)return;
        var line=Stroke(CircleSteps,Mathf.Min(radius,width),tint,true);
        for(int j=0;j<CircleSteps;j++)
            circlePoints[j]=at+CircleDirections[j]*radius;
        line.SetPositions(circlePoints);
    }

    private void Mark(Sprite sprite,Vector2 center,float w,float h,Color tint,float angle=0)
    {
        if(!sprite)return;
        if(artCount==marks.Count)
        {
            var obj=new GameObject("Attack accent");
            obj.transform.SetParent(arena.transform,false);
            var sr=obj.AddComponent<SpriteRenderer>();
            sr.sortingOrder=10;
            marks.Add(sr);
        }
        var m=marks[artCount++];
        m.enabled=true;
        m.sprite=sprite;
        Draw(m,center,w,h,tint);
        m.transform.rotation=Quaternion.Euler(0,0,angle);
    }

    private void NumberAt(int beat,Vector2 point)
    {
        if(labelCount==numbers.Count)
        {
            var obj=new GameObject("Beat number");
            obj.transform.SetParent(arena.transform,false);
            var text=obj.AddComponent<TextMeshPro>();
            text.font=actText.font;
            text.alignment=TextAlignmentOptions.Center;
            text.fontSize=3.8f;
            text.color=new Color(.48f,.84f,1f);
            text.sortingOrder=13;
            text.rectTransform.sizeDelta=new Vector2(4f,1f);
            numbers.Add(text);
        }
        var number=numbers[labelCount++];
        number.enabled=true;
        number.SetText("PULSE {0}",(float)beat);
        number.transform.position=point;
    }

    private void RenderZones(float dt,Rect area)
    {
        lineCount=artCount=labelCount=0;
        Vector2 player=heart.transform.position;
        if(phase==2 && encounter==3)
        {
            float u=Mathf.Max(0f,phaseAge-AirGrace);
            float motion=u*1.32f;
            Vector2 target=area.center+new Vector2(Mathf.Min(4.25f,area.width*.25f)*Mathf.Sin(motion*1.19f),
                area.height*(.19f*Mathf.Sin(motion*1.86f)-.08f));
            Vector2 center=Vector2.Lerp(airStart,target,Mathf.SmoothStep(0f,1f,phaseAge/AirGrace));
            float startRadius=Mathf.Min(area.width*.24f,1.75f-.07f*waveNumber);
            float r=Mathf.Lerp(startRadius,startRadius*finalBubbleScale,u/(AirDuration-AirGrace));
            bool outside=(player-center).sqrMagnitude>r*r;
            Draw(dimmer,area.center,area.width,area.height,Fade(Violet,outside?.6f:.28f));
            CircleAt(center,r,.18f,Fade(Cyan,.25f));
            CircleAt(center,r,.054f,Cyan);
            Mark(dimmer.sprite,center,r*2.25f,r*2.25f,Fade(Cyan,.34f));
            for(int j=0;j<14;j++)
            {
                float a=j*(Mathf.PI/7f)+u*.58f;
                float size=.14f+.06f*(j%3);
                Mark(bubbleArt,center+new Vector2(Mathf.Cos(a),Mathf.Sin(a))*r,size,size,Cyan);
            }
            if(u>0f && outside) Hurt();
        }

        for(int j=zones.Count-1;j>=0;j--)
        {
            WarningZone z=zones[j];
            float previousAge=z.age;
            z.age+=dt;
            // A long frame must still show and resolve the locked cross once.
            if(encounter==2 && phase==2 && previousAge<z.delay && z.age>=z.delay+z.duration)
                z.age=z.delay;
            if(z.age>=z.delay+z.duration){zones.RemoveAt(j);continue;}
            zones[j]=z;
            bool live=z.age>=z.delay;
            float progress=Mathf.Clamp01((z.age-z.delay)/z.duration);
            float windup=Mathf.Clamp01(z.age/z.delay);
            Vector2 p=z.point;
            float radius=z.radius;
            Color hue=encounter switch {1=>Crimson,2=>Cyan,3=>Violet,_=>Hot};
            bool pulse=encounter==2 && phase==2;
            if (pulse) hue=new Color(.08f,.46f,1f);
            Color edge=live?(pulse ? new Color(.38f,.8f,1f) : Color.white):Fade(hue,.58f+.42f*windup);
            if(live && previousAge<z.delay && lastStrikeFrame!=Time.frameCount)
            {
                lastStrikeFrame=Time.frameCount;
                PrototypeAudio.Play(z.kind == Hazard.Gate ? PrototypeAudio.Cue.Rush :
                    z.kind == Hazard.Column || z.kind == Hazard.Row || z.kind == Hazard.Ring ?
                    PrototypeAudio.Cue.Ray : PrototypeAudio.Cue.Beam);
            }
            switch(z.kind)
            {
                case Hazard.Gate:
                    float y=Mathf.Lerp(area.yMax,area.yMin,progress);
                    for(int side=-1;side<=1;side+=2)
                    {
                        float end=side<0?area.xMin:area.xMax;
                        float start=p.x+side*radius;
                        Vector2 a=new Vector2(start,y), b=new Vector2(end,y);
                        Bar(a,b,.45f,Fade(hue,live?.87f:.26f));
                        Bar(a,b,.075f,edge);
                        for(float dist=.2f;dist<Mathf.Abs(end-start);dist+=.46f)
                            Mark(redArt,a+Vector2.right*side*dist,.46f,.46f,Fade(hue,live?1f:.55f),dist*51f);
                        Mark(oxygenCore.sprite,a,.32f,.32f,Cyan);
                    }
                    if(live && Mathf.Abs(player.y-y)<.22f+heartRadius && Mathf.Abs(player.x-p.x)>radius-heartRadius)Hurt();
                    break;
                case Hazard.Column:
                case Hazard.Row:
                    bool row=z.kind==Hazard.Row;
                    Vector2 from=row?new Vector2(area.xMin,p.y):new Vector2(p.x,area.yMax);
                    Vector2 to=row?new Vector2(area.xMax,p.y):new Vector2(p.x,area.yMin);
                    Vector2 offset=(row?Vector2.up:Vector2.right)*radius;
                    Bar(from,to,radius*2,Fade(hue,live?.58f:.13f));
                    Bar(from-offset,to-offset,.04f,edge);
                    Bar(from+offset,to+offset,.04f,edge);
                    Bar(from,Vector2.Lerp(from,to,windup),live?.13f:.045f,edge);
                    if(z.beat>0 && !live) NumberAt(z.beat,new Vector2(area.xMin+Mathf.Min(area.width*.5f,1.85f),area.yMax-area.height*.15f));
                    if(live)
                    {
                        Mark(arcArt,(from+to)*.5f,2*radius,(from-to).magnitude,pulse ? new Color(.32f,.75f,1f) : Color.white,row?90:0);
                        if(Mathf.Abs(row?player.y-p.y:player.x-p.x)<radius+heartRadius)Hurt();
                    }
                    break;
                case Hazard.Ring:
                    float r=radius*(1-progress);
                    CircleAt(p,r,.31f,Fade(hue,.5f));
                    CircleAt(p,r,live?.115f:.05f,edge);
                    Mark(oxygenCore.sprite,p,.34f,.34f,hue);
                    if(!live) CircleAt(p,1.15f*(1-windup),.04f,hue);
                    if(live && Mathf.Abs(Vector2.Distance(player,p)-r)<heartRadius+.08f) Hurt();
                    break;
                default:
                    CircleAt(p,radius,.065f,edge);
                    Mark(dimmer.sprite,p,radius*2.5f,radius*2.5f,Fade(hue,live?.96f:.3f));
                    if(!live) CircleAt(p,radius*windup,.04f,hue);
                    else
                    {
                        float s=radius*(1.52f-progress);
                        Mark(z.kind==Hazard.Mine?bubbleArt:oxygenCore.sprite,p,s,s,hue);
                        if(Vector2.Distance(player,p)<radius+heartRadius)Hurt();
                    }
                    break;
            }
        }
        for(int i=lineCount;i<strokes.Count;i++) strokes[i].enabled=false;
        for(int i=artCount;i<marks.Count;i++) marks[i].enabled=false;
        for(int i=labelCount;i<numbers.Count;i++) numbers[i].enabled=false;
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
        PrototypeAudio.Play(heavy ? PrototypeAudio.Cue.HeavyRay : PrototypeAudio.Cue.Ray);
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

    private HeartfirePhase heartfire;
    private Transform gun, muzzle;
    private SpriteRenderer barrel, flash;
    private Vector3 barrelRest;
    private float flashTime;


    private const float KickDuration = .145f;
    private readonly SpriteRenderer[] bursts = new SpriteRenderer[8];
    private readonly float[] burstLife = new float[8];
    private int nextBurst;

    private void PreparePulseArt()
    {
        var weapon = Resources.Load<Sprite>("HeartCombat/PulseGun");
        var flare = Resources.Load<Sprite>("HeartCombat/PulseFlash");
        var burst = Resources.Load<Sprite>("HeartCombat/PulseBurst");
        if (weapon)
        {
            barrel.sprite = weapon;
            barrel.transform.localScale = Vector3.one;
            barrel.transform.localPosition = new Vector3(.465f, -.026f, 0f);
        }
        if (flare) flash.sprite = flare;
        var bolt = Resources.Load<Sprite>("HeartCombat/PulseBolt");
        foreach (var slot in shots)
        {
            if (bolt)
            {
                slot.visual.sprite = bolt;
                slot.visual.color = Color.white;
                slot.visual.transform.localScale = Vector3.one * 1.15f;
            }
            slot.visual.sortingOrder = 18;
        }
        if (burst)
            for (int i = 0; i < bursts.Length; i++)
            {
                var fx = new GameObject("Pulse impact").AddComponent<SpriteRenderer>();
                fx.transform.SetParent(arena.transform, false);
                fx.sprite = burst;
                fx.sortingOrder = 20;
                fx.enabled = false;
                bursts[i] = fx;
            }
    }

    private void PulseImpact(Vector2 point)
    {
        var fx = bursts[nextBurst];
        if (!fx) return;
        fx.transform.SetPositionAndRotation(point, Quaternion.Euler(0, 0, nextBurst * 37f));
        fx.transform.localScale = Vector3.one * .62f;
        fx.color = Color.white;
        fx.enabled = true;
        burstLife[nextBurst] = .13f;
        nextBurst = (nextBurst + 1) % bursts.Length;
    }

    private void TickBursts(float dt)
    {
        for (int i = 0; i < bursts.Length; i++)
        {
            var fx = bursts[i];
            if (!fx || !fx.enabled) continue;
            burstLife[i] -= dt;
            float fade = Mathf.Clamp01(burstLife[i] / .13f);
            fx.enabled = fade > 0f;
            fx.transform.localScale = Vector3.one * (1.45f - .83f * fade);
            fx.color = new Color(1f, 1f, 1f, fade);
        }
    }

    private void EquipGun()
    {
        // Copy just the rig. Heartfire's arena, movement and projectile pools stay off.
        heartfire = FindAnyObjectByType<HeartfirePhase>(FindObjectsInactive.Include);
        if (!heartfire || !heartfire.gunPivot || !heartfire.gunSprite ||
            !heartfire.muzzle || !heartfire.muzzleFlash)
        {
            Debug.LogWarning("Missing Heartfire gun. Using heart-origin shots.", this);
            return;
        }
        gun = Instantiate(heartfire.gunPivot, arena.transform, true);
        gun.name = "Boss Heart Gun";
        barrel = gun.GetChild(heartfire.gunSprite.transform.GetSiblingIndex()).GetComponent<SpriteRenderer>();
        muzzle = gun.GetChild(heartfire.muzzle.GetSiblingIndex());
        flash = gun.GetChild(heartfire.muzzleFlash.transform.GetSiblingIndex()).GetComponent<SpriteRenderer>();
        PreparePulseArt();
        barrelRest = barrel.transform.localPosition;
        HideGun();
    }

    private void HideGun()
    {
        if (!gun) return;
        foreach (var fx in bursts) if (fx) fx.enabled = false;
        flashTime = 0f;
        flash.enabled = false;
        barrel.transform.localRotation = Quaternion.identity;
        barrel.transform.localPosition = barrelRest;
        gun.gameObject.SetActive(false);
    }

    private void TickGun(float dt)
    {
        Vector2 origin = heart.transform.position;
        Vector2 offset = (Vector2)boss.transform.position - origin;
        Vector2 direction = offset.sqrMagnitude > .0001f ? offset.normalized : Vector2.up;
        if (gun)
        {
            float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
            if (gun.gameObject.activeSelf)
                angle = Mathf.MoveTowardsAngle(gun.eulerAngles.z, angle, heartfire.aimSpeed * dt);
            else
                gun.gameObject.SetActive(true);
            gun.SetPositionAndRotation(heart.transform.position, Quaternion.Euler(0f, 0f, angle));
            direction = gun.right;
            // At point-blank range the muzzle can extend through the boss.
            if (offset.sqrMagnitude > ((Vector2)muzzle.position - origin).sqrMagnitude)
                origin = muzzle.position;
        }

        TickBursts(dt);
        flashTime -= dt;
        if (Time.time >= nextShotTime && HeartShotInput.Pressed && Array.Exists(shots, slot => !slot.armed))
        {
            Launch(shots, origin, origin + direction * (offset.magnitude + 2f), shotSpeed, 0f, .1f);
            nextShotTime = Time.time + gunCooldown * lab.Funds.FireDelay;
            flashTime = gun ? KickDuration : 0f;
            PrototypeAudio.Play(PrototypeAudio.Cue.Bolt);
        }
        if (!gun) return;
        float kick = Mathf.Clamp01(flashTime / KickDuration);
        float slide = kick * kick;
        barrel.transform.localPosition = barrelRest - Vector3.right * (.105f * slide);
        barrel.transform.localRotation = Quaternion.Euler(0, 0, 7f * slide);
        float flare = Mathf.Clamp01((flashTime - .065f) / .08f);
        flash.enabled = flare > 0f;
        flash.color = new Color(1f, 1f, 1f, Mathf.Sqrt(flare));
        flash.transform.localScale = new Vector3(.52f + .65f * flare, .5f + .6f * flare, 1f);
        flash.transform.localPosition = muzzle.localPosition + new Vector3(.17f * flare, .04f * slide, 0f);
    }

    private void MoveHeart(float dt, Rect area)
    {
        cooldown = Mathf.Max(0f, cooldown - dt);
        dash = Mathf.Max(0f, dash - dt);
        invulnerable = Mathf.Max(0f, invulnerable - dt);
        Vector2 position = heart.transform.position;
        float speed = moveSpeed * lab.Funds.Speed * (slowdown > 0 ? .45f : 1f);
        Vector2 step = MovementStep(position, area, speed * dt);

        if (dash <= 0f && step.sqrMagnitude > .000001f) heading = step.normalized;
        if (cooldown <= 0f && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.LeftShift) ||
            Input.GetKeyDown(KeyCode.RightShift)))
        {
            dash = dashDuration;
            cooldown = dashCooldown;
            PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
        }
        if (dash > 0f) step = heading * (dashSpeed * dt);
        SetHeartPosition(LimitBossMovement(position, position + step, area));
    }

    private void UpdateCombatHints()
    {
        string fire = Time.time < nextShotTime ? "RELOADING" : "CLICK / Z · FIRE";
        dashText.text = cooldown > 0f
            ? $"{fire}     DASH {cooldown:0.0}s"
            : Time.time < nextShotTime ? "RELOADING     SPACE / SHIFT · DASH"
            : "CLICK / Z · FIRE     SPACE / SHIFT · DASH";
    }

    private Vector2 MovementStep(Vector2 position, Rect area, float distance)
    {
        Vector2 currentPointer = Input.mousePosition;
        if (currentPointer != pointer) mouseActive = true;
        pointer = currentPointer;
        Vector2 keyboard = new Vector2(
            Axis(KeyCode.D, KeyCode.RightArrow, KeyCode.A, KeyCode.LeftArrow),
            Axis(KeyCode.W, KeyCode.UpArrow, KeyCode.S, KeyCode.DownArrow));
        Vector2 step = keyboard.normalized * (distance);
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
            step = Vector2.ClampMagnitude(ClampToArena(target, area) - position, distance);
        }
        return step;
    }

    private int Axis(KeyCode positive, KeyCode positiveArrow, KeyCode negative, KeyCode negativeArrow)
    {
        bool allowWasd = current != lineup[0];
        return (Input.GetKey(positiveArrow) || (allowWasd && Input.GetKey(positive)) ? 1 : 0)
            - (Input.GetKey(negativeArrow) || (allowWasd && Input.GetKey(negative)) ? 1 : 0);
    }

    // The boss occupies the top of the arena. Sweep the heart against its
    // animated bounds so even a full dash in one frame cannot cross the sprite.
    private Vector2 LimitBossMovement(Vector2 from, Vector2 target, Rect area)
    {
        Vector2 to = ClampToArena(target, area);
        Bounds art = boss.bounds;
        Vector3 size = playerArt ? playerArt.bounds.extents : Vector3.zero;
        float padding = Mathf.Max(heartRadius, Mathf.Max(size.x, size.y)) + .08f;
        float left = art.min.x - padding;
        float right = art.max.x + padding;
        float bottom = art.min.y - padding;

        // A pose change can expand the sprite onto a stationary player.
        if (from.x > left && from.x < right && from.y > bottom)
        {
            float side = from.x < art.center.x ? left : right;
            if (Mathf.Abs(from.x - side) < from.y - bottom)
            {
                from.x = side;
                to.x = side == left ? Mathf.Min(to.x, left) : Mathf.Max(to.x, right);
            }
            else
            {
                from.y = bottom;
                to.y = Mathf.Min(to.y, bottom);
            }
        }
        if (from.y <= bottom && to.y <= bottom) return to;

        // Test only the part of the path above the lower edge.
        float entryX = from.x, exitX = to.x;
        if (from.y <= bottom || to.y <= bottom)
        {
            float x = Mathf.Lerp(from.x, to.x, (bottom - from.y) / (to.y - from.y));
            if (from.y <= bottom) entryX = x;
            else exitX = x;
        }
        if (Mathf.Max(entryX, exitX) <= left || Mathf.Min(entryX, exitX) >= right)
            return to;
        if (entryX <= left) to.x = left;
        else if (entryX >= right) to.x = right;
        else to.y = bottom;
        return ClampToArena(to, area);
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
    private float slowdown, elapsed;
    private readonly float[] poolTime = new float[4];
    private const int CellCapacity = 48;
    private bool trackingAttacks;
    [Header("Targeting - Thrombus onwards")]
    [Tooltip("Time to dodge after a projectile or warning stops following the heart.")]
    [Range(.1f, .45f)] public float aimLockSeconds = .22f;
    private readonly Vector2[] cellSpeed = new Vector2[CellCapacity];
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
        ResetWarnings();
        Array.Clear(poolTime, 0, poolTime.Length);
        Array.Clear(cellTime, 0, cellTime.Length);
        slowdown = 0f;
    }

    private void Hurt()
    {
        if (dash > 0f || invulnerable > 0f || heart.RemainingLives <= 0) return;
        invulnerable = recoveryTime;
        lab.TakeHit();
        if ((current == lineup[0] || phase != 2) && heart.RemainingLives > 0 && Time.time >= hitReady && tauntPages == null &&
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
        if (good == 5 && ScoreManager.Instance) ScoreManager.Instance.AddScore(ScoreManager.FinalRhythm);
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

    private void Emit(Vector2 at, Vector2 velocity, int kind, float spin = 0f)
    {
        for(int i=0;i<cells.Length;i++)
        {
            if(cellTime[i]>0)continue;
            cellTime[i]=.001f;
            cellKind[i]=kind;
            chipped[i]=false;
            turnRate[i] = spin;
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
    private void TickBiology(float dt,Rect area)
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
            if(turnRate[i]!=0f) cellSpeed[i]=Quaternion.Euler(0,0,turnRate[i]*dt)*cellSpeed[i];
            Vector2 v = cellSpeed[i];
            Vector2 point=before+v*dt;
            float size=kind==Clot ? .95f : kind==Fragment ? .28f : kind==Charge ? .6f : .43f;
            Color tint=kind==Drop?Amber:kind==Spark?Cyan:kind==Shadow?Violet:Crimson;
            if (trackingAttacks && encounter==4) tint=Hot;
            if (kind == Clot && chipped[i]) tint = Color.Lerp(Crimson,Color.white,.6f);
            if (kind == PulseHeart) { size = .36f; tint = Cyan; }
            Draw(art,point,size,size,tint);
            float radius=heartRadius+size*.4f;
            bool contact=SegmentDistanceSquared(pos,before,point)<=radius*radius;
            bool split=kind==Clot && age>1.27f;
            bool outside=point.x<area.xMin-.1f||point.x>area.xMax+.1f||point.y<area.yMin-.1f||point.y>area.yMax+.1f;
            if(contact||split||outside||age>(trackingAttacks ? 8f : 5f))
            {
                cellTime[i]=0;
                art.gameObject.SetActive(false);
                if(contact)Hurt();
                else if(split&&!outside)
                    Spray(point,point+Vector2.down,10,36f,3.05f+.14f*waveNumber,Fragment);
            }
        }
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
            default: return 1f;
        }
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
                if (delay <= 0f)
                {
                    ShowBeam(slot);
                    PrototypeAudio.Play(PrototypeAudio.Cue.Ray);
                }
                else PrototypeAudio.Play(PrototypeAudio.Cue.Charge);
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
                if (playerShot)
                {
                    float pulse = Mathf.Sin(slot.age * 42f);
                    slot.visual.transform.localScale = new Vector3(1.16f + .09f*pulse, 1.14f - .09f*pulse, 1f);
                }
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
                PulseImpact(to);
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
                    PulseImpact(target + (slot.from - target).normalized * bossRadius);
                    health--;
                    if (ScoreManager.Instance) ScoreManager.Instance.AddScore(ScoreManager.BossHit);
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
        lab?.Dispose();
        lab = null;
        MusicIndex = 0;
        if (backdrop) Destroy(backdrop.gameObject);
        backdrop = null;
        foreach (var fx in bursts) if (fx) Destroy(fx.gameObject);
        if (gun) Destroy(gun.gameObject);
        gun = null;
        EndDivide();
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
