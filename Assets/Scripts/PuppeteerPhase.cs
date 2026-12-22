using System;
using System.Collections;
using DG.Tweening;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;
using Random = UnityEngine.Random;

public sealed class PuppeteerPhase : MonoBehaviour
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
        [NonSerialized] public SpriteRenderer beamCore;
    }

    [Header("Saved Scene Objects")]
    public HeartHitEffect heart;
    public HeartMouseControl normalMovement;
    public GameObject arena;
    public Transform boundsMin, boundsMax;
    public SpriteRenderer boss;
    public GameObject hud;
    public TMP_Text actText, dashText;
    public Image healthFill;
    public AttackSlot[] strings, sticks, blackHearts, beams, shots;

    [Header("Puppeteer Presentation")]
    [SerializeField] private Transform leftHand = null, rightHand = null;
    [SerializeField] private SpriteRenderer arenaFrame = null;
    [SerializeField] private CanvasGroup tauntPanel = null;
    [SerializeField] private TMP_Text tauntText = null;
    [SerializeField] private AudioClip impactSound = null;

    [Header("Encounter")]
    [Min(4)] public int bossHealth = 200;
    [Min(.05f)] public float shotInterval = .18f;
    [Min(1f)] public float shotSpeed = 19f;
    [Min(1f)] public float moveSpeed = 9f;
    [Min(1f)] public float dashSpeed = 24f;
    [Min(.05f)] public float dashDuration = .17f;
    [Min(.1f)] public float dashCooldown = 2.1f;
    [Min(.05f)] public float heartRadius = .15f;
    [Min(.1f)] public float bossRadius = .5f;
    [Tooltip("Inset from the arena bounds to the inside of the box frame, in world units.")]
    [SerializeField] private Vector2 beamBorderInset = new Vector2(.56f, .24f);
    [Min(0)] public int victoryPoints = 2000;

    private static readonly string[] Acts =
        { "I · TANGLED HEARTS", "II · A LITTLE SNIP", "III · CENTER STAGE", "IV · FINAL CURTAIN" };
    private const float BeamIgnition = .12f;
    private const float BeamFade = .18f;
    private const float CenterStageBeamDelay = .82f;
    private const float FinalCurtainBeamDelay = .96f;
    private static readonly string[] ActTaunts =
    {
        "You brought a heart to a string fight?",
        "All that dodging. Did you forget to shoot?",
        "I drew you a line. You still walked into it?",
        "Go on. Dash early. I'm counting on it."
    };
    private static readonly string[] HitTaunts =
    {
        "That was the rehearsal.",
        "You dodged straight into it. Impressive.",
        "Was that your plan, or did I improvise for you?"
    };
    private static readonly Color WarningStart = new Color(1f, .38f, .68f, .48f);
    private static readonly Color WarningEnd = new Color(1f, .86f, .96f, .92f);
    private Camera gameplayCamera;
    private HeartTrail trail;
    private Vector3 bossHome;
    private Quaternion bossHomeRotation;
    private Vector3 bossHomeScale;
    private Sequence bossPose;
    private Sequence tauntSequence;
    private Tween framePulse, cameraShake;
    private Vector3 leftHome, rightHome, cameraHome;
    private Color frameHome;
    private AudioSource impactSource;
    private Texture2D beamCoreTexture;
    private Sprite beamCoreSprite;
    private float nextHitTaunt;
    private int volley, hitTaunt;
    private bool hasBossHome;
    private Vector2 pointer, heading;
    private float dash, cooldown, invulnerable;
    private int health;
    private bool mouseActive;
    private Rect Bounds => Rect.MinMaxRect(boundsMin.position.x, boundsMin.position.y,
        boundsMax.position.x, boundsMax.position.y);

    public IEnumerator Play()
    {
        gameplayCamera = Camera.main;
        if (arena == null || hud == null || heart == null || boss == null || gameplayCamera == null)
        {
            Debug.LogError("The Puppeteer needs its saved arena, HUD, heart and gameplay camera.", this);
            yield break;
        }

        if (normalMovement != null) normalMovement.enabled = false;
        Cursor.visible = false;
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) { trail.Clear(); trail.Emitting = true; }
        bossHome = boss.transform.localPosition;
        bossHomeRotation = boss.transform.localRotation;
        bossHomeScale = boss.transform.localScale;
        if (leftHand != null) leftHome = leftHand.localPosition;
        if (rightHand != null) rightHome = rightHand.localPosition;
        if (arenaFrame != null) frameHome = arenaFrame.color;
        cameraHome = gameplayCamera.transform.localPosition;
        hitTaunt = 0;
        nextHitTaunt = Time.time + 3f;
        PrepareBeamCores(strings);
        PrepareBeamCores(beams);
        hasBossHome = true;
        arena.SetActive(true);
        hud.SetActive(true);
        ClearAttacks();
        ResetSlots(shots);
        Rect area = Bounds;
        SetHeartPosition(new Vector2(area.center.x, area.yMin + area.height * .25f));
        pointer = Input.mousePosition;
        mouseActive = false;
        heading = Vector2.up;
        dash = cooldown = invulnerable = 0f;
        health = Mathf.Max(4, bossHealth);
        int startingHealth = health;
        int act = 0;
        float nextAttack = 1.8f, nextShot = 0f;
        ShowAct(act);

        while (health > 0 && heart.RemainingLives > 0)
        {
            float dt = Time.deltaTime;
            if (dt <= 0f) { yield return null; continue; }
            MoveHeart(dt, area);
            nextShot -= dt;
            if (nextShot <= 0f && FireHeld())
            {
                nextShot = shotInterval;
                Vector2 origin = heart.transform.position;
                Vector2 target = boss.transform.position;
                Launch(shots, origin, target + (target - origin).normalized * 2f, shotSpeed, 0f, .1f);
            }

            TickSlots(shots, dt, true);
            healthFill.fillAmount = Mathf.Clamp01((float)health / startingHealth);
            if (health <= 0) break;
            int currentAct = Mathf.Min(3, (startingHealth - health) * 4 / startingHealth);
            if (currentAct != act)
            {
                act = currentAct;
                ClearAttacks();
                heart.RestoreLife();
                ShowAct(act);
                nextAttack = 1.8f;
            }

            nextAttack -= dt;
            if (nextAttack <= 0f) nextAttack = StartPattern(act, area);
            TickSlots(strings, dt);
            TickSlots(sticks, dt);
            TickSlots(blackHearts, dt);
            TickSlots(beams, dt);
            yield return null;
        }

        ClearAttacks();
        ResetSlots(shots);
        if (health <= 0)
        {
            if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(victoryPoints);
            actText.text = "HEART UNBOUND";
            dashText.text = "";
            PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
            yield return new WaitForSeconds(1.5f);
        }
        Finish();
    }

    private void ShowAct(int act)
    {
        volley = 0;
        actText.text = Acts[act];
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        PoseBoss(.14f, act == 3 ? -8f : -4f, new Vector2(.94f, 1.09f), .18f, .38f);
        ShowTaunt(ActTaunts[act], 2.2f);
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
        float handLift = settle <= 0f ? .25f : .15f + Mathf.Max(0f, lift);
        float handSpread = settle <= 0f ? .15f : .14f + Mathf.Abs(tilt) * .016f;
        if (leftHand != null)
            bossPose.Join(leftHand.DOLocalMove(leftHome + new Vector3(-handSpread, handLift), snap).SetEase(Ease.OutCubic));
        if (rightHand != null)
            bossPose.Join(rightHand.DOLocalMove(rightHome + new Vector3(handSpread, handLift * .77f), snap).SetEase(Ease.OutCubic));
        if (settle <= 0f) return;
        bossPose.AppendInterval(.06f);
        bossPose.Append(body.DOLocalMoveY(bossHome.y, settle).SetEase(Ease.OutQuart));
        bossPose.Join(body.DOLocalRotateQuaternion(bossHomeRotation, settle).SetEase(Ease.OutQuart));
        bossPose.Join(body.DOScale(bossHomeScale, settle).SetEase(Ease.OutQuart));
        if (leftHand != null) bossPose.Join(leftHand.DOLocalMove(leftHome, settle).SetEase(Ease.OutQuart));
        if (rightHand != null) bossPose.Join(rightHand.DOLocalMove(rightHome, settle).SetEase(Ease.OutQuart));
    }

    private void ShowTaunt(string message, float hold)
    {
        if (tauntPanel == null || tauntText == null) return;
        tauntSequence?.Kill();
        tauntPanel.gameObject.SetActive(true);
        tauntPanel.alpha = 0f;
        tauntText.text = message;
        tauntText.maxVisibleCharacters = 0;
        tauntSequence = DOTween.Sequence().SetAutoKill(false);
        tauntSequence.Append(tauntPanel.DOFade(1f, .095f));
        tauntSequence.Join(DOTween.To(() => tauntText.maxVisibleCharacters,
            count => tauntText.maxVisibleCharacters = count, message.Length, message.Length * .021f)
            .SetEase(Ease.Linear));
        tauntSequence.AppendInterval(hold);
        tauntSequence.Append(tauntPanel.DOFade(0f, .22f));
        tauntSequence.OnComplete(() => tauntPanel.gameObject.SetActive(false));
    }

    private void PlayBeamImpact(bool heavy)
    {
        PrototypeAudio.Play(PrototypeAudio.Cue.Beam);
        if (impactSound != null)
        {
            if (impactSource == null)
            {
                impactSource = gameObject.AddComponent<AudioSource>();
                impactSource.playOnAwake = false;
            }
            impactSource.PlayOneShot(impactSound, heavy ? .57f : .34f);
        }
        if (arenaFrame != null)
        {
            framePulse?.Kill();
            arenaFrame.color = Color.Lerp(frameHome, new Color(1f, .44f, .61f, frameHome.a), heavy ? .76f : .52f);
            framePulse = arenaFrame.DOColor(frameHome, heavy ? .26f : .17f).SetEase(Ease.OutQuad).SetAutoKill(false);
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

    private static bool FireHeld() =>
        (Mouse.current != null && Mouse.current.leftButton.isPressed) ||
        (Keyboard.current != null && Keyboard.current.zKey.isPressed);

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
        Vector2 step = keyboard.normalized * (moveSpeed * dt);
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
            step = Vector2.ClampMagnitude(ClampToArena(target, area) - position, moveSpeed * dt);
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

    private float StartPattern(int act, Rect area)
    {
        int sweep = (volley++ & 1) == 0 ? 1 : -1;
        Vector2 target = heart.transform.position;
        float top = area.yMax, bottom = area.yMin, left = area.xMin, right = area.xMax;
        Vector2 bossMuzzle = new Vector2(boss.transform.position.x, top);
        switch (act)
        {
            case 0:
                PoseBoss(.10f, -5f, new Vector2(1.07f, .93f), .08f, .32f);
                PlayBeamImpact(false);
                int safeLane = Random.Range(0, 6);
                for (int i = 0; i < 6; i++)
                {
                    float x = Mathf.Lerp(left, right, (i + .5f) / 6f);
                    if (i != safeLane)
                        Begin(strings, new Vector2(x, top), new Vector2(x, bottom), 0f, .61f, .4f);
                }
                return 1.86f;
            case 1:
                PoseBoss(-.08f, 9f, new Vector2(.94f, 1.06f), .12f, .38f);
                float y = Mathf.Lerp(bottom, top, Random.Range(.15f, .85f));
                Launch(blackHearts, new Vector2(left, y), new Vector2(right, y), 5f, .85f, .48f);
                y = bottom + top - y;
                Launch(blackHearts, new Vector2(right, y), new Vector2(left, y), 5f, .85f, .48f);
                for (int i = -1; i <= 1; i++) AimStick(bossMuzzle, target, i * 12f, .65f);
                return 1.55f;
            case 2:
                PoseBoss(-.11f, 7f, new Vector2(1.06f, .92f), .22f, 0f);
                PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
                float xTarget = Mathf.Clamp(target.x, left + 1f, right - 1f);
                Begin(beams, new Vector2(xTarget - sweep, top), new Vector2(xTarget + sweep, bottom),
                    CenterStageBeamDelay, .59f, .75f, showWarning: true);
                for (int i = -2; i <= 2; i++) AimStick(bossMuzzle, target, i * 10f, CenterStageBeamDelay, showWarning: true);
                return 2.11f;
            default:
                PoseBoss(-.16f, -9f, new Vector2(1.11f, .88f), .25f, 0f);
                PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
                float yTarget = Mathf.Clamp(target.y, bottom + .55f, top - .55f);
                Begin(beams, new Vector2(left, yTarget - .55f * sweep), new Vector2(right, yTarget + .55f * sweep),
                    FinalCurtainBeamDelay, .69f, .8f, showWarning: true);
                Vector2 entry = new Vector2(left, Mathf.Lerp(bottom, top, Random.Range(.15f, .85f)));
                Launch(blackHearts, entry, new Vector2(right, target.y), 6f, FinalCurtainBeamDelay, .48f);
                int gap = Random.Range(0, 6);
                for (int i = 0; i < 7; i++)
                {
                    float x = Mathf.Lerp(left, right, (i + .5f) / 7f);
                    if (i != gap && i != gap + 1)
                        Launch(sticks, new Vector2(x, top), new Vector2(x, bottom), 5.5f,
                            FinalCurtainBeamDelay, .16f, showWarning: true);
                }
                return 2.25f;
        }
    }

    private void AimStick(Vector2 origin, Vector2 target, float angle, float delay, bool showWarning = false)
    {
        Vector2 direction = target - origin;
        if (direction.sqrMagnitude < .001f) direction = Vector2.down;
        direction = Quaternion.Euler(0f, 0f, angle) * direction.normalized;
        float distance = HeartstormAttack.RayLength(Bounds, origin, direction);
        Launch(sticks, origin, origin + direction * distance, 5.5f, delay, .16f, showWarning);
    }

    private void Launch(AttackSlot[] pool, Vector2 from, Vector2 to, float speed, float delay, float width,
        bool showWarning = false)
    {
        Begin(pool, from, to, delay, Mathf.Max(.02f, Vector2.Distance(from, to) / speed), width, showWarning);
    }

    private void Begin(AttackSlot[] pool, Vector2 from, Vector2 to, float delay, float duration, float width,
        bool showWarning = false)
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

    private void TickSlots(AttackSlot[] pool, float dt, bool playerShot = false)
    {
        foreach (AttackSlot slot in pool)
        {
            if (!slot.armed) continue;
            float previous = slot.age;
            slot.age += dt;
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
                bool heavy = slot.delay >= FinalCurtainBeamDelay;
                PlayBeamImpact(heavy);
                PoseBoss(heavy ? .24f : .16f, heavy ? -12f : -8f,
                    new Vector2(.93f, heavy ? 1.17f : 1.11f), .07f, .36f);
            }

            // The beam is already visible while it ignites, giving the player time to dash clear.
            float liveAge = slot.age - slot.delay - (slot.isBeam ? BeamIgnition : 0f);
            bool attackLive = slot.visual.gameObject.activeInHierarchy &&
                (!slot.isBeam || (liveAge >= 0f && liveAge < slot.duration));

            Vector2 target = playerShot ? boss.transform.position : heart.transform.position;
            float radius = playerShot ? bossRadius : heartRadius + slot.width * .5f;
            if ((playerShot || attackLive) && !slot.hit && SegmentDistanceSquared(target, from, to) <= radius * radius)
            {
                if (playerShot)
                {
                    health--;
                    if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(5);
                    ResetSlot(slot);
                }
                else if (dash <= 0f && invulnerable <= 0f && heart.RemainingLives > 0)
                {
                    slot.hit = true;
                    invulnerable = 1.5f;
                    heart.PlayHitEffect();
                    if (heart.RemainingLives > 0 && Time.time >= nextHitTaunt)
                    {
                        ShowTaunt(HitTaunts[hitTaunt++ % HitTaunts.Length], 1.45f);
                        nextHitTaunt = Time.time + 4f;
                    }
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
        Vector2 inset = Vector2.Max(beamBorderInset, Vector2.zero) +
            new Vector2(Mathf.Abs(axis.y), Mathf.Abs(axis.x)) * (width * .5f);
        Rect area = Bounds;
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

    private void PrepareBeamCores(AttackSlot[] pool)
    {
        if (pool == null) return;
        if (beamCoreSprite == null)
        {
            const int pixels = 32;
            beamCoreTexture = new Texture2D(pixels, 4, TextureFormat.RGBA32, false)
            {
                name = "Puppeteer beam light profile",
                wrapMode = TextureWrapMode.Clamp,
                filterMode = FilterMode.Bilinear
            };
            var colors = new Color[pixels * 4];
            for (int x = 0; x < pixels; x++)
            {
                float distance = Mathf.Abs((x + .5f) / pixels * 2f - 1f);
                float light = 1f - Mathf.SmoothStep(.06f, .34f, distance);
                float glow = (1f - distance) * (1f - distance) * .36f;
                Color color = Color.Lerp(new Color(1f, .32f, .56f), new Color(1f, .94f, .74f), light);
                color.a = Mathf.Max(light * .96f, glow);
                for (int y = 0; y < 4; y++) colors[y * pixels + x] = color;
            }
            beamCoreTexture.SetPixels(colors);
            beamCoreTexture.Apply(false, true);
            beamCoreSprite = Sprite.Create(beamCoreTexture, new Rect(0, 0, pixels, 4), new Vector2(.5f, .5f),
                pixels, 0, SpriteMeshType.FullRect);
        }
        foreach (AttackSlot slot in pool)
        {
            if (slot == null || slot.visual == null || slot.beamCore != null) continue;
            var light = new GameObject("Beam Core").AddComponent<SpriteRenderer>();
            light.transform.SetParent(slot.visual.transform.parent, false);
            light.transform.position = slot.visual.transform.position;
            light.sprite = beamCoreSprite;
            light.sharedMaterial = slot.visual.sharedMaterial;
            light.sortingLayerID = slot.visual.sortingLayerID;
            light.sortingOrder = slot.visual.sortingOrder + 1;
            light.gameObject.SetActive(false);
            slot.beamCore = light;
        }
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
        if (slot.beamCore != null)
        {
            slot.beamCore.color = new Color(1f, 1f, 1f, (.75f + ignition * .25f) * (1f - fade));
            FitLine(slot.beamCore, slot.from, slot.to, width);
            if (!slot.beamCore.gameObject.activeSelf) slot.beamCore.gameObject.SetActive(true);
        }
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
        slot.visual.gameObject.SetActive(false);
        if (slot.beamCore != null) slot.beamCore.gameObject.SetActive(false);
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

    private void Finish()
    {
        bossPose?.Kill();
        bossPose = null;
        tauntSequence?.Kill();
        tauntSequence = null;
        framePulse?.Kill();
        framePulse = null;
        cameraShake?.Kill();
        cameraShake = null;
        if (tauntPanel != null) tauntPanel.gameObject.SetActive(false);
        if (hasBossHome && boss != null)
        {
            boss.transform.localPosition = bossHome;
            boss.transform.localRotation = bossHomeRotation;
            boss.transform.localScale = bossHomeScale;
            if (leftHand != null) leftHand.localPosition = leftHome;
            if (rightHand != null) rightHand.localPosition = rightHome;
            if (arenaFrame != null) arenaFrame.color = frameHome;
            if (gameplayCamera != null) gameplayCamera.transform.localPosition = cameraHome;
        }
        hasBossHome = false;
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (arena != null) arena.SetActive(false);
        if (hud != null) hud.SetActive(false);
    }

    private void OnDisable() => Finish();

    private void OnDestroy()
    {
        if (beamCoreSprite != null) Destroy(beamCoreSprite);
        if (beamCoreTexture != null) Destroy(beamCoreTexture);
    }
}
