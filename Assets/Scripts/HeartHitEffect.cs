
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

    private Sprite originalSprite;
    private Coroutine hitRoutine;

    void Awake()
    {
        if (heartRenderer == null)
            heartRenderer = GetComponent<SpriteRenderer>();

        if (heartAnimator == null)
            heartAnimator = GetComponent<Animator>();

        if (heartRenderer != null)
            originalSprite = heartRenderer.sprite;
    }

    public void PlayHitEffect()
    {
        if (hitRoutine != null)
            StopCoroutine(hitRoutine);

        hitRoutine = StartCoroutine(HitEffect());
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
    }
}
