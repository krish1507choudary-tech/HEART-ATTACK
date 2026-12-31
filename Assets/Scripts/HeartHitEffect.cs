
using UnityEngine;
using System.Collections;

public class HeartHitEffect : MonoBehaviour
{
    [Header("Heart")]
    public SpriteRenderer heartRenderer;
    public Animator heartAnimator;
    public Sprite whiteHeartSprite;
    public float heartFlashDuration = 0.25f;

    [Header("Lives")]
    public SpriteRenderer[] lifeHearts;
    public Sprite whiteLifeSprite;

    [Tooltip("Active = 10 hearts. Inactive = unlimited hearts.")]
    [SerializeField] private GameObject healthSwitch;
    private const int HeartCount = 10;
    private bool Unlimited => healthSwitch != null && !healthSwitch.activeSelf;

    [Header("Game Over")]
    public GameObject gameOverPanel;

    private Sprite[] fullLifeSprites;
    private Coroutine hitRoutine;
    private int remainingLives;
    private bool gameOver = false;
    private int lastSoundFrame = -1;
    public int RemainingLives => remainingLives;

    void Awake()
    {
        if (heartRenderer == null)
            heartRenderer = GetComponent<SpriteRenderer>();

        if (heartAnimator == null)
            heartAnimator = GetComponent<Animator>();

        PreparePulse();

        if (healthSwitch != null) PrepareTenHearts();
        remainingLives = lifeHearts.Length;
        fullLifeSprites = new Sprite[lifeHearts.Length];
        for (int i = 0; i < lifeHearts.Length; i++)
            if (lifeHearts[i] != null)
                fullLifeSprites[i] = lifeHearts[i].sprite;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
    }

    private void PrepareTenHearts()
    {
        if (lifeHearts.Length < 2 || HeartCount <= lifeHearts.Length) return;
        var template = lifeHearts[0];
        var end = lifeHearts[lifeHearts.Length - 1];
        if (template == null || end == null) return;

        var icons = new SpriteRenderer[HeartCount];
        System.Array.Copy(lifeHearts, icons, lifeHearts.Length);
        Vector3 anchor = end.transform.position;
        float spacing = Mathf.Abs(anchor.x - template.transform.position.x) / (lifeHearts.Length - 1);
        spacing = Mathf.Max(spacing, template.bounds.size.x) * .66f;
        for (int i = lifeHearts.Length; i < icons.Length; i++)
        {
            icons[i] = Instantiate(template, template.transform.parent);
            icons[i].name = "Life Heart " + (i + 1);
        }
        for (int i = 0; i < icons.Length; i++)
        {
            if (icons[i] == null) continue;
            int column = i % 5, row = i / 5;
            icons[i].transform.position = anchor - new Vector3((4 - column) * spacing, row * spacing);
            icons[i].transform.localScale *= .64f;
        }
        lifeHearts = icons;
    }

    private void Update()
    {
        // Switching to unlimited during play also refills any spent icons.
        if (Unlimited && !gameOver && remainingLives > 0 && remainingLives < lifeHearts.Length)
            RefillHearts();
    }

    private void RefillHearts()
    {
        while (remainingLives > 0 && remainingLives < lifeHearts.Length)
            RestoreLife();
    }

    public void RestoreLife()
    {
        if (remainingLives <= 0 || remainingLives >= lifeHearts.Length) return;
        SpriteRenderer lifeHeart = lifeHearts[remainingLives++];
        if (lifeHeart == null) return;
        lifeHeart.sprite = fullLifeSprites[remainingLives - 1];
        Animator lifeAnimator = lifeHeart.GetComponent<Animator>();
        if (lifeAnimator != null) lifeAnimator.enabled = true;
    }

    public void PlayHitEffect()
    {
        if (gameOver || remainingLives <= 0)
            return;

        // A Black Heart removes two lives in one frame; play one impact sound.
        if (lastSoundFrame != Time.frameCount)
        {
            PrototypeAudio.Play(PrototypeAudio.Cue.Hit);
            lastSoundFrame = Time.frameCount;
        }

        LoseLife();

        if (hitRoutine != null)
            StopCoroutine(hitRoutine);

        hitRoutine = StartCoroutine(HitEffect());
    }


    void LoseLife()
    {
        if (Unlimited) return;
        if (remainingLives <= 0)
            return;

        remainingLives--;

        if (remainingLives < lifeHearts.Length)
        {
            SpriteRenderer lifeHeart = lifeHearts[remainingLives];

            if (lifeHeart != null)
            {
                // Stop animation from overriding the white sprite
                Animator lifeAnimator =
                    lifeHeart.GetComponent<Animator>();

                if (lifeAnimator != null)
                    lifeAnimator.enabled = false;

                if (whiteLifeSprite != null)
                {
                    lifeHeart.sprite = whiteLifeSprite;
                }
                else
                {
                    Debug.LogError("White Life Sprite is not assigned!");
                }
            }
        }

        Debug.Log("Lives remaining: " + remainingLives);
    }


    private Material flashMaterial;
    private Material normalMaterial;
    private bool flashing;
    private static readonly int PulseId = Shader.PropertyToID("_Pulse");

    private void PreparePulse()
    {
        Shader shader = Resources.Load<Shader>("PrototypeVisuals/HeartImpact");
        if (shader != null && shader.isSupported)
            flashMaterial = new Material(shader) { name = "Heart impact (player only)" };
        else
            Debug.LogError("HeartImpact shader missing or unsupported.", this);
    }

    private IEnumerator HitEffect()
    {
        // Change only the RGB of the animated heart. Keep the current sprite,
        // original alpha, animation, sorting order and collider throughout.
        if (heartRenderer != null && flashMaterial != null)
        {
            if (!flashing) normalMaterial = heartRenderer.sharedMaterial;
            flashing = true;
            heartRenderer.sharedMaterial = flashMaterial;
            flashMaterial.SetFloat(PulseId, 1f);
        }

        // Each white beat must survive several rendered frames, including at low FPS.
        float duration = Mathf.Max(.36f, heartFlashDuration);
        yield return new WaitForSeconds(duration * .36f);
        if (flashing) flashMaterial.SetFloat(PulseId, 0f);
        yield return new WaitForSeconds(duration * .23f);
        if (flashing) flashMaterial.SetFloat(PulseId, 1f);
        yield return new WaitForSeconds(duration * .27f);
        RestoreHitVisuals();
        yield return new WaitForSeconds(duration * .14f);
        hitRoutine = null;
        if (remainingLives <= 0) GameOver();
    }

    private void RestoreHitVisuals()
    {
        if (flashing && heartRenderer != null)
            heartRenderer.sharedMaterial = normalMaterial;
        flashing = false;
    }

    private void OnDisable()
    {
        if (hitRoutine != null) StopCoroutine(hitRoutine);
        hitRoutine = null;
        RestoreHitVisuals();
    }

    private void OnDestroy()
    {
        if (flashMaterial != null) Destroy(flashMaterial);
    }

    void GameOver()
    {
        gameOver = true;
        PrototypeAudio.Play(PrototypeAudio.Cue.Over);

        Debug.Log("GAME OVER!");

        if (gameOverPanel != null)
        {
            GameOverPresentation.Open(gameOverPanel, ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0, Time.timeSinceLevelLoad);
        }

        Time.timeScale = 0f;
    }
}
