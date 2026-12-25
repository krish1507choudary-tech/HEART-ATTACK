
using UnityEngine;
using UnityEngine.UI;
using System.Collections;

public class HeartHitEffect : MonoBehaviour
{
    [Header("Heart")]
    public SpriteRenderer heartRenderer;
    public Animator heartAnimator;
    public Sprite whiteHeartSprite;
    public float heartFlashDuration = 0.25f;

    [Header("Screen Flash")]
    public Image screenFlash;
    public Color flashColor = new Color(1f, 0.2f, 0.5f, 0.45f);
    public float screenFlashDuration = 0.15f;

    [Header("Lives")]
    public SpriteRenderer[] lifeHearts;
    public Sprite whiteLifeSprite;

    [Tooltip("Active = 10 hearts. Inactive = unlimited hearts.")]
    [SerializeField] private GameObject healthSwitch;
    private const int HeartCount = 10;
    private bool Unlimited => healthSwitch != null && !healthSwitch.activeSelf;

    [Header("Game Over")]
    public GameObject gameOverPanel;

    private Sprite originalSprite;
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

        if (heartRenderer != null)
            originalSprite = heartRenderer.sprite;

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
        if (gameOver)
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


    IEnumerator HitEffect()
    {
        if (heartAnimator != null)
            heartAnimator.enabled = false;

        if (heartRenderer != null && whiteHeartSprite != null)
            heartRenderer.sprite = whiteHeartSprite;

        if (screenFlash != null)
        {
            screenFlash.color = flashColor;
            screenFlash.enabled = true;
        }

        yield return new WaitForSeconds(heartFlashDuration);

        if (heartAnimator != null)
        {
            heartAnimator.enabled = true;
        }
        else if (heartRenderer != null)
        {
            heartRenderer.sprite = originalSprite;
        }

        yield return new WaitForSeconds(
            Mathf.Max(0f, screenFlashDuration - heartFlashDuration)
        );

        if (screenFlash != null)
        {
            Color color = screenFlash.color;
            color.a = 0f;
            screenFlash.color = color;
        }

        hitRoutine = null;

        if (remainingLives <= 0)
            GameOver();
    }

    void GameOver()
    {
        gameOver = true;
        PrototypeAudio.Play(PrototypeAudio.Cue.Over);

        Debug.Log("GAME OVER!");

        if (gameOverPanel != null)
        {
            gameOverPanel.SetActive(true);
            GameOverPresentation presentation = gameOverPanel.GetComponent<GameOverPresentation>();
            if (presentation != null)
                presentation.Show(ScoreManager.Instance != null ? ScoreManager.Instance.CurrentScore : 0,
                    Time.timeSinceLevelLoad);
        }

        Time.timeScale = 0f;
    }
}
