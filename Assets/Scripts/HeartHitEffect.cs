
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

        remainingLives = lifeHearts.Length;
        fullLifeSprites = new Sprite[lifeHearts.Length];
        for (int i = 0; i < lifeHearts.Length; i++)
            if (lifeHearts[i] != null)
                fullLifeSprites[i] = lifeHearts[i].sprite;

        if (gameOverPanel != null)
            gameOverPanel.SetActive(false);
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
