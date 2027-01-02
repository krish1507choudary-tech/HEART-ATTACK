using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

public class HeartUnlockManager : MonoBehaviour
{
    [Header("Unlock Settings")]
    public int unlockScore = 90;

    [Header("Circle")]
    public GameObject protectionCircle;
    [SerializeField, Min(0f)] private float circleFadeDuration = 0.8f;

    [Header("Particle Effect")]
    public ParticleSystem circleDisappearEffect;

    [Header("Unlock Message")]
    public GameObject heartUnlockedText;

    [Header("Wand")]
    public GameObject wandObject;

    [Header("Heart Movement")]
    [SerializeField] private HeartMouseControl heartMouseControl;

    [Header("Beam Warning")]
    [SerializeField] private SpriteRenderer beamWarning;
    [SerializeField, Min(0.1f)] private float warningDuration = 0.85f;
    [SerializeField, Min(0.1f)] private float warningScale = 3f;

    [Header("Beam Attack")]
    [SerializeField] private SpriteRenderer beamAttack;
    [SerializeField, Min(0.1f)] private float beamDuration = 0.34f;

    [Header("Beam Sequence")]
    [SerializeField, Min(1)] private int beamCount = 7;
    [SerializeField, Min(0.1f)] private float beamSpawnInterval = 0.72f;
    [SerializeField, Min(0.01f)] private float beamWidth = 0.6f;
    [SerializeField, Min(0f)] private float recoveryDuration = 1.3f;

    [Header("After Beams - Vertical Dodge")]
    [SerializeField] private HeartstringsPhase heartstringsPhase;

    [Header("After Heartstrings - Automatic Shooter")]
    [SerializeField] private HeartfirePhase heartfirePhase;

    [Header("After Heartfire - Cannon Encounter")]
    [SerializeField] private HeartstormPhase heartstormPhase;

    [Header("After Heartstorm - Boss Encounter")]
    [SerializeField] private HeartBossRun bossRun;

    public bool BeamPhaseActive { get; private set; }
    public bool BeamPhaseCompleted { get; private set; }

    private sealed class BeamShot
    {
        public GameObject root;
        public SpriteRenderer warning;
        public SpriteRenderer attack;
        public Vector2 center;
        public float angle;
        public float length;
        public bool firing;
        public bool hitHeart;
    }

    private readonly List<BeamShot> shots = new List<BeamShot>();
    private readonly List<Collider2D> overlaps = new List<Collider2D>();
    private readonly List<GameObject> popups = new List<GameObject>();
    private HeartHitEffect heartHitEffect;
    private Camera gameplayCamera;
    private ShieldAbility shieldAbility;
    private bool shieldWasEnabled;
    private BlackHeartSpawner[] blackHeartSpawners;
    private bool[] blackHeartSpawnerStates;
    private Vector3 heartStartPosition;
    private Vector3 wandStartPosition;
    private Vector3 circleStartPosition;

    private static readonly Color32 WarningPink = new Color32(193, 57, 167, 255);
    private bool heartUnlocked;
    private Coroutine messageRoutine;

    private void Awake()
    {
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Confined;
        if (heartMouseControl != null)
            heartStartPosition = heartMouseControl.transform.position;
        if (wandObject != null)
            wandStartPosition = wandObject.transform.position;
        if (protectionCircle != null)
            circleStartPosition = protectionCircle.transform.position;
        if (beamWarning != null)
        {
            beamWarning.gameObject.SetActive(false);
        }
        if (beamAttack != null)
            beamAttack.gameObject.SetActive(false);
    }

    [Header("Gameplay Music")]
    [SerializeField, Range(0f, 1f)] private float musicVolume = .38f;
    [SerializeField, Range(.2f, 3f)] private float crossfadeSeconds = 1.15f;
    private static readonly string[] TrackNames = {
        "VitalSigns", "GildedLock", "Redline", "FaultLine", "OxygenDebt", "TerminalVelocity"
    };
    private AudioSource music, outgoing;
    private int playingTrack = -1;
    private float fade, master;
    private ResourceRequest preload;
    private int loadingTrack = -1;
    private HeartbeatDefense presentation;

    private AudioSource MusicChannel()
    {
        var channel = gameObject.AddComponent<AudioSource>();
        channel.playOnAwake = false;
        channel.spatialBlend = 0f;
        channel.loop = true;
        channel.volume = 0f;
        return channel;
    }

    private void LoadTrack(int index)
    {
        loadingTrack = index;
        preload = Resources.LoadAsync<AudioClip>("EncounterMusic/" + TrackNames[index]);
    }

    private void StartMusic()
    {
        music = MusicChannel();
        outgoing = MusicChannel();
        LoadTrack(0);
    }

    private void UpdateMusic()
    {
        if (!music) return;
        int wanted = bossRun ? bossRun.MusicIndex : 0;
        float dt = Time.unscaledDeltaTime;
        bool audible = Time.timeScale > 0f && HeartAlive();
        if (wanted != playingTrack && audible)
        {
            if (loadingTrack != wanted) LoadTrack(wanted);
            if (preload != null && preload.isDone)
            {
                AudioClip clip = preload.asset as AudioClip;
                preload = null;
                if (clip)
                {
                    (outgoing, music) = (music, outgoing);
                    music.Stop();
                    music.clip = clip;
                    music.volume = 0f;
                    music.Play();
                    playingTrack = wanted;
                    fade = 0f;
                    // Prepare the next encounter while the current theme is playing.
                    LoadTrack((wanted + 1) % TrackNames.Length);
                }
                else Debug.LogWarning("Missing encounter music: " + TrackNames[wanted], this);
            }
        }

        master = Mathf.MoveTowards(master, audible ? musicVolume : 0f, .85f * dt);
        fade = Mathf.Min(1f, fade + dt / Mathf.Max(.2f, crossfadeSeconds));
        music.volume = master * Mathf.Sin(fade * Mathf.PI * .5f);
        if (outgoing.clip)
        {
            outgoing.volume = master * Mathf.Cos(fade * Mathf.PI * .5f);
            if (fade >= 1f)
            {
                outgoing.Stop();
                outgoing.clip = null;
            }
        }
    }

    private void OnEnable()
    {
        if (music) music.UnPause();
        if (outgoing) outgoing.UnPause();
    }

    private void Start()
    {
        StartMusic();
        var shield = FindAnyObjectByType<ShieldAbility>();
        if (wandObject && shield && Camera.main && ScoreManager.Instance && ScoreManager.Instance.scoreNumberText)
            presentation = new HeartbeatDefense(wandObject.transform, Camera.main, shield, ScoreManager.Instance);

        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
    }

    private void Update()
    {
        if (heartUnlocked || ScoreManager.Instance == null)
            return;

        if (ScoreManager.Instance.CurrentScore >= unlockScore)
        {
            heartUnlocked = true;
            BeamPhaseActive = true;
            StartCoroutine(UnlockHeart());
        }
    }

    private IEnumerator UnlockHeart()
    {
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        gameplayCamera = Camera.main;
        if (heartMouseControl != null)
        {
            heartHitEffect = heartMouseControl.GetComponent<HeartHitEffect>();
            shieldAbility = heartMouseControl.GetComponent<ShieldAbility>();
        }

        // Keep this phase focused on dodging; resume the spawners afterward.
        blackHeartSpawners = FindObjectsByType<BlackHeartSpawner>();
        blackHeartSpawnerStates = new bool[blackHeartSpawners.Length];
        for (int i = 0; i < blackHeartSpawners.Length; i++)
        {
            blackHeartSpawnerStates[i] = blackHeartSpawners[i].enabled;
            blackHeartSpawners[i].enabled = false;
        }
        foreach (BlackHeartMovement enemy in FindObjectsByType<BlackHeartMovement>())
            Destroy(enemy.gameObject);

        EnemySpawner spawner = EnemySpawner.Instance;

        foreach (EnemyMovement stick in FindObjectsByType<EnemyMovement>())
        {
            if (spawner != null)
                spawner.ReturnEnemy(stick.gameObject);
            else
                stick.gameObject.SetActive(false);
        }

        if (protectionCircle != null)
        {
            if (circleDisappearEffect != null)
            {
                ParticleSystem effect = Instantiate(
                    circleDisappearEffect,
                    protectionCircle.transform.position,
                    Quaternion.identity);

                effect.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

                ParticleSystem.MainModule settings = effect.main;
                settings.startDelay = 0f;

                effect.Play(true);
            }

            SpriteRenderer circleSprite =
                protectionCircle.GetComponentInChildren<SpriteRenderer>();

            if (circleSprite != null && circleFadeDuration > 0f)
            {
                Color originalColor = circleSprite.color;
                Color transparentColor = originalColor;
                transparentColor.a = 0f;

                float elapsed = 0f;
                while (elapsed < circleFadeDuration)
                {
                    elapsed += Time.deltaTime;
                    float progress = Mathf.Clamp01(elapsed / circleFadeDuration);

                    circleSprite.color = Color.Lerp(
                        originalColor, transparentColor, progress);

                    yield return null;
                }

                protectionCircle.SetActive(false);
                circleSprite.color = originalColor;
            }
            else
            {
                protectionCircle.SetActive(false);
            }
        }

        if (wandObject != null)
            wandObject.SetActive(false);

        if (shieldAbility != null)
        {
            shieldWasEnabled = shieldAbility.enabled;
            shieldAbility.enabled = false;
            if (shieldAbility.shieldObject != null)
                shieldAbility.shieldObject.SetActive(false);
        }

        ShowPhaseMessage("HEART UNLOCKED!");

        Cursor.visible = false;

        if (heartMouseControl != null)
            heartMouseControl.enabled = true;

        Debug.Log("HEART UNLOCKED!");

        if (beamWarning != null && beamAttack != null &&
            heartMouseControl != null && gameplayCamera != null)
        {
            beamWarning.gameObject.SetActive(false);
            beamAttack.gameObject.SetActive(false);
            int firstDirection = Random.Range(0, 4);
            float[] angles = { 0f, 90f, 45f, -45f };
            for (int i = 0; i < beamCount && HeartAlive(); i++)
            {
                StartCoroutine(FireBeam(angles[(firstDirection + i) % angles.Length]));
                if (i < beamCount - 1)
                    yield return new WaitForSeconds(beamSpawnInterval);
            }

            while (shots.Count > 0)
                yield return null;

            if (!HeartAlive())
            {
                yield break;
            }

            yield return new WaitForSeconds(recoveryDuration);
        }

        if (HeartAlive() && heartstringsPhase != null && heartstringsPhase.isActiveAndEnabled)
        {
            if (heartMouseControl != null) heartMouseControl.enabled = false;
            if (messageRoutine != null) StopCoroutine(messageRoutine);
            if (heartUnlockedText != null) heartUnlockedText.SetActive(false);
            yield return heartstringsPhase.Play();
        }

        if (HeartAlive() && heartfirePhase != null && heartfirePhase.isActiveAndEnabled)
        {
            if (heartMouseControl != null) heartMouseControl.enabled = false;
            yield return heartfirePhase.Play();
        }

        if (HeartAlive() && heartstormPhase != null && heartstormPhase.isActiveAndEnabled)
            yield return heartstormPhase.Play();

        if (HeartAlive() && bossRun != null && bossRun.isActiveAndEnabled)
        {
            yield return bossRun.Play();
            // The story normally loads the menu itself. Handle wins without a cutscene too.
            if (bossRun.Completed)
            {
                yield return SceneManager.LoadSceneAsync("Main Menu");
                yield break;
            }
        }

        if (HeartAlive())
            RestoreDefense();
    }

    private bool HeartAlive()
    {
        return heartHitEffect == null || heartHitEffect.RemainingLives > 0;
    }

    private IEnumerator FireBeam(float angle)
    {
        // Snapshot the heart once. Moving afterward must let the player dodge.
        Vector2 target = heartMouseControl.transform.position;
        Vector2 direction = Quaternion.Euler(0f, 0f, angle) * Vector2.right;
        float depth = gameplayCamera.WorldToViewportPoint(heartMouseControl.transform.position).z;
        Vector2 min = gameplayCamera.ViewportToWorldPoint(new Vector3(0f, 0f, depth));
        Vector2 max = gameplayCamera.ViewportToWorldPoint(new Vector3(1f, 1f, depth));
        float enter = float.NegativeInfinity;
        float exit = float.PositiveInfinity;
        ClipAxis(target.x, direction.x, min.x, max.x, ref enter, ref exit);
        ClipAxis(target.y, direction.y, min.y, max.y, ref enter, ref exit);
        if (enter > exit || float.IsInfinity(enter) || float.IsInfinity(exit))
            yield break;

        BeamShot shot = new BeamShot
        {
            root = new GameObject("Beam Shot"),
            center = target + direction * ((enter + exit) * 0.5f),
            angle = angle,
            length = exit - enter + 0.5f
        };
        shot.root.transform.SetParent(transform, false);
        shot.warning = Instantiate(beamWarning, shot.root.transform);
        shot.attack = Instantiate(beamAttack, shot.root.transform);
        shot.warning.gameObject.SetActive(false);
        shot.attack.gameObject.SetActive(false);
        shots.Add(shot);

        // One broad dash per texture tile, matching the scene-view reference.
        shot.warning.drawMode = SpriteDrawMode.Tiled;
        shot.warning.tileMode = SpriteTileMode.Continuous;
        shot.warning.transform.localScale = new Vector3(warningScale, warningScale, 1f);
        shot.warning.size = new Vector2(shot.length / warningScale, beamWarning.sprite.bounds.size.y);
        shot.warning.transform.SetPositionAndRotation(
            new Vector3(shot.center.x, shot.center.y, heartMouseControl.transform.position.z),
            Quaternion.Euler(0f, 0f, angle));
        shot.warning.color = WarningPink;
        shot.warning.gameObject.SetActive(true);
        PrototypeAudio.Play(PrototypeAudio.Cue.Charge);

        float elapsed = 0f;
        while (elapsed < warningDuration)
        {
            if (!HeartAlive()) break;
            shot.warning.color = Color.Lerp(WarningPink, Color.white,
                Mathf.Clamp01(elapsed / warningDuration));
            yield return null;
            elapsed += Time.deltaTime;
        }

        if (HeartAlive())
        {
            shot.warning.color = Color.white;
            yield return null;
        }
        shot.warning.gameObject.SetActive(false);
        if (HeartAlive())
        {
            shot.firing = true;
            PrototypeAudio.Play(PrototypeAudio.Cue.Ray);
            shot.attack.color = Color.white;
            shot.attack.gameObject.SetActive(true);
            Animator animator = shot.attack.GetComponent<Animator>();
            if (animator != null)
            {
                animator.Rebind();
                animator.Update(0f);
            }

            elapsed = 0f;
            while (elapsed < beamDuration && HeartAlive())
            {
                CheckBeamDamage(shot);
                yield return null;
                elapsed += Time.deltaTime;
            }
            shot.firing = false;
            shot.attack.gameObject.SetActive(false);

            if (!shot.hitHeart && HeartAlive())
            {
                if (ScoreManager.Instance != null)
                    ScoreManager.Instance.AddScore(ScoreManager.Beam);
                PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
                ShowDodgePopup();
            }
        }

        shots.Remove(shot);
        Destroy(shot.root);
    }

    private static void ClipAxis(float origin, float direction, float min, float max,
        ref float enter, ref float exit)
    {
        if (Mathf.Abs(direction) < 0.0001f)
        {
            if (origin < min || origin > max)
                enter = float.PositiveInfinity;
            return;
        }
        float a = (min - origin) / direction;
        float b = (max - origin) / direction;
        enter = Mathf.Max(enter, Mathf.Min(a, b));
        exit = Mathf.Min(exit, Mathf.Max(a, b));
    }

    private void LateUpdate()
    {
        UpdateMusic();
        presentation?.Refresh(bossRun && bossRun.arena && bossRun.arena.activeInHierarchy);
        // Keep the pointer hidden in every gameplay phase, even after refocusing.
        if (Application.isFocused && HeartAlive())
        {
            Cursor.visible = false;
            if (Cursor.lockState != CursorLockMode.Confined)
                Cursor.lockState = CursorLockMode.Confined;
        }
        // Aseprite can give every animation frame an offset pivot. Center the
        // visible sprite after the Animator updates, using that frame's bounds.
        foreach (BeamShot shot in shots)
        {
            if (!shot.firing || shot.attack.sprite == null) continue;
            Bounds bounds = shot.attack.sprite.bounds;
            Vector3 scale = new Vector3(beamWidth / bounds.size.x,
                shot.length / bounds.size.y, 1f);
            Quaternion rotation = Quaternion.Euler(0f, 0f, shot.angle - 90f);
            shot.attack.transform.localScale = scale;
            Vector3 center = new Vector3(shot.center.x, shot.center.y,
                heartMouseControl.transform.position.z);
            shot.attack.transform.SetPositionAndRotation(
                center - rotation * Vector3.Scale(bounds.center, scale), rotation);
        }
    }

    private void CheckBeamDamage(BeamShot shot)
    {
        if (shot.hitHeart || heartHitEffect == null) return;
        ContactFilter2D filter = new ContactFilter2D { useTriggers = true };
        overlaps.Clear();
        Physics2D.OverlapBox(shot.center, new Vector2(shot.length, beamWidth),
            shot.angle, filter, overlaps);
        foreach (Collider2D hit in overlaps)
        {
            if (hit.GetComponentInParent<HeartHitEffect>() != heartHitEffect) continue;
            // Shield and wand children are not the heart's damage collider.
            if (!hit.CompareTag("Heart")) continue;
            shot.hitHeart = true;
            heartHitEffect.PlayHitEffect();
            break;
        }
    }

    private void ShowDodgePopup()
    {
        GameObject popup = new GameObject("Dodge Score");
        popups.Add(popup);
        TextMeshPro text = popup.AddComponent<TextMeshPro>();
        if (ScoreManager.Instance != null && ScoreManager.Instance.scoreNumberText != null)
            text.font = ScoreManager.Instance.scoreNumberText.font;
        text.text = "DODGE +" + ScoreManager.Beam;
        text.fontSize = 3f;
        text.alignment = TextAlignmentOptions.Center;
        text.sortingOrder = 100;
        text.color = Color.white;
        popup.transform.position = heartMouseControl.transform.position + Vector3.up * 0.8f;
        popup.transform.localScale = Vector3.one * 0.5f;
        StartCoroutine(FadePopup(popup, text));
    }

    private IEnumerator FadePopup(GameObject popup, TextMeshPro text)
    {
        float elapsed = 0f;
        while (elapsed < 0.8f)
        {
            popup.transform.position += Vector3.up * Time.deltaTime * 0.6f;
            elapsed += Time.deltaTime;
            text.alpha = 1f - Mathf.Clamp01(elapsed / 0.8f);
            yield return null;
        }
        popups.Remove(popup);
        Destroy(popup);
    }

    private void RestoreDefense()
    {
        // Return to the original stationary defense setup before spawning resumes.
        if (heartMouseControl != null)
        {
            heartMouseControl.enabled = false;
            heartMouseControl.transform.position = heartStartPosition;
        }
        if (wandObject != null)
            wandObject.transform.position = wandStartPosition;
        if (protectionCircle != null)
            protectionCircle.transform.position = circleStartPosition;

        BeamPhaseActive = false;
        BeamPhaseCompleted = true;
        ShowPhaseMessage("THE WAND RETURNS!");
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        if (wandObject != null)
            wandObject.SetActive(true);
        if (protectionCircle != null)
            protectionCircle.SetActive(true);
        if (shieldAbility != null)
            shieldAbility.enabled = shieldWasEnabled;
        if (blackHeartSpawners != null)
            for (int i = 0; i < blackHeartSpawners.Length; i++)
                if (blackHeartSpawners[i] != null)
                    blackHeartSpawners[i].enabled = blackHeartSpawnerStates[i];
        Cursor.visible = false;
        Debug.Log("THE WAND RETURNS!");
    }

    private void ShowPhaseMessage(string label)
    {
        if (heartUnlockedText == null) return;
        TMP_Text message = heartUnlockedText.GetComponent<TMP_Text>();
        if (message == null) return;
        if (messageRoutine != null) StopCoroutine(messageRoutine);

        RectTransform rect = message.rectTransform;
        rect.anchorMin = new Vector2(0.1f, 0.72f);
        rect.anchorMax = new Vector2(0.9f, 0.86f);
        rect.pivot = new Vector2(0.5f, 0.5f);
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        message.text = label;
        message.alignment = TextAlignmentOptions.Center;
        message.textWrappingMode = TextWrappingModes.NoWrap;
        message.enableAutoSizing = true;
        message.fontSizeMin = 18f;
        message.fontSizeMax = 40f;
        message.margin = new Vector4(12f, 8f, 12f, 8f);
        message.raycastTarget = false;
        message.color = new Color(1f, 0.82f, 0.93f, 0f);
        heartUnlockedText.SetActive(true);
        messageRoutine = StartCoroutine(FadePhaseMessage(message));
    }

    private IEnumerator FadePhaseMessage(TMP_Text message)
    {
        float elapsed = 0f;
        const float duration = 2f;
        while (elapsed < duration)
        {
            elapsed += Time.deltaTime;
            message.alpha = Mathf.Min(Mathf.Clamp01(elapsed / 0.2f),
                Mathf.Clamp01((duration - elapsed) / 0.35f));
            yield return null;
        }
        heartUnlockedText.SetActive(false);
        messageRoutine = null;
    }

    private void ClearShots()
    {
        foreach (BeamShot shot in shots)
            if (shot.root != null) Destroy(shot.root);
        shots.Clear();
    }

    private void OnDisable()
    {
        if (music) music.Pause();
        if (outgoing) outgoing.Pause();
        StopAllCoroutines();
        ClearShots();
        foreach (GameObject popup in popups)
            if (popup != null) Destroy(popup);
        popups.Clear();
    }

    private void OnApplicationFocus(bool hasFocus)
    {
        if (!hasFocus || !HeartAlive()) return;
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;
    }
}
