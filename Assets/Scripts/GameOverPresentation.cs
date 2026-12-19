using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>A result screen that keeps animating while gameplay is paused.</summary>
public class GameOverPresentation : MonoBehaviour
{
    [Header("Saved UI Objects")]
    public CanvasGroup overlay;
    public RectTransform card;
    public RectTransform leftHeart;
    public RectTransform rightHeart;
    public TMP_Text scoreText;
    public TMP_Text bestText;
    public TMP_Text timeText;
    public GameObject newBestBadge;
    public Button retryButton;
    public Button menuButton;
    public RectTransform[] burstStars;
    public AudioSource gameplayMusic;

    [Header("Juice")]
    [Min(0.1f)] public float popDuration = 0.6f;
    [Min(0.1f)] public float scoreRevealDuration = 0.85f;
    [Min(0.1f)] public float transitionDuration = 0.25f;
    [Range(0f, 1f)] public float musicDuckAmount = 0.25f;
    public string mainMenuScene = "Main Menu";

    private const string BestScoreKey = "HeartAttack.HighScore";
    private Vector2 cardPosition, leftPosition, rightPosition;
    private Vector3 cardScale, leftScale, rightScale;
    private Quaternion leftRotation, rightRotation;
    private Vector2[] starDestinations;
    private Vector3[] starScales;
    private Graphic[] starGraphics;
    private Color[] starColors;
    private bool ready, leaving, shown;

    private void Awake()
    {
        if (card != null) { cardPosition = card.anchoredPosition; cardScale = card.localScale; }
        if (leftHeart != null)
        {
            leftPosition = leftHeart.anchoredPosition; leftScale = leftHeart.localScale;
            leftRotation = leftHeart.localRotation;
        }
        if (rightHeart != null)
        {
            rightPosition = rightHeart.anchoredPosition; rightScale = rightHeart.localScale;
            rightRotation = rightHeart.localRotation;
        }
        int count = burstStars != null ? burstStars.Length : 0;
        starDestinations = new Vector2[count]; starScales = new Vector3[count];
        starGraphics = new Graphic[count]; starColors = new Color[count];
        for (int i = 0; i < count; i++)
        {
            if (burstStars[i] == null) continue;
            starDestinations[i] = burstStars[i].anchoredPosition;
            starScales[i] = burstStars[i].localScale;
            starGraphics[i] = burstStars[i].GetComponent<Graphic>();
            if (starGraphics[i] != null) starColors[i] = starGraphics[i].color;
        }
    }

    public void Show(int score, float survivalSeconds)
    {
        if (shown) return;
        shown = true;
        ready = leaving = false;
        if (gameplayMusic != null) gameplayMusic.volume *= musicDuckAmount;
        transform.SetAsLastSibling();
        int previousBest = PlayerPrefs.GetInt(BestScoreKey, 0);
        int best = Mathf.Max(previousBest, score);
        bool record = score > previousBest;
        if (record) { PlayerPrefs.SetInt(BestScoreKey, best); PlayerPrefs.Save(); }
        if (newBestBadge != null) newBestBadge.SetActive(record);
        if (scoreText != null) scoreText.text = "0";
        if (bestText != null) bestText.text = "0";
        if (timeText != null)
        {
            int seconds = Mathf.Max(0, Mathf.FloorToInt(survivalSeconds));
            timeText.text = (seconds / 60).ToString("00") + ":" + (seconds % 60).ToString("00");
        }
        if (overlay != null)
        {
            overlay.alpha = 0f;
            overlay.interactable = false;
            overlay.blocksRaycasts = true;
        }
        StartCoroutine(Reveal(score, best, record));
    }

    private IEnumerator Reveal(int score, int best, bool record)
    {
        float elapsed = 0f, tickTimer = 0f;
        float revealEnd = Mathf.Max(popDuration, 0.25f + scoreRevealDuration);
        while (elapsed < revealEnd && !leaving)
        {
            float dt = Time.unscaledDeltaTime;
            elapsed += dt; tickTimer += dt;
            float pop = Mathf.Clamp01(elapsed / popDuration);
            float back = EaseOutBack(pop);
            if (overlay != null) overlay.alpha = Mathf.Clamp01(elapsed / 0.2f);
            if (card != null)
            {
                card.localScale = cardScale * Mathf.LerpUnclamped(0.82f, 1f, back);
                card.anchoredPosition = cardPosition + Vector2.down * (42f * (1f - pop) * (1f - pop));
            }
            float split = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((elapsed - 0.08f) / 0.45f));
            if (leftHeart != null)
            {
                leftHeart.anchoredPosition = Vector2.Lerp(new Vector2(0f, leftPosition.y), leftPosition, split);
                leftHeart.localRotation = Quaternion.Slerp(Quaternion.identity, leftRotation, split);
            }
            if (rightHeart != null)
            {
                rightHeart.anchoredPosition = Vector2.Lerp(new Vector2(0f, rightPosition.y), rightPosition, split);
                rightHeart.localRotation = Quaternion.Slerp(Quaternion.identity, rightRotation, split);
            }
            float counter = Mathf.Clamp01((elapsed - 0.25f) / scoreRevealDuration);
            float countEase = 1f - Mathf.Pow(1f - counter, 3f);
            if (scoreText != null) scoreText.text = Mathf.RoundToInt(score * countEase).ToString();
            if (bestText != null) bestText.text = Mathf.RoundToInt(best * countEase).ToString();
            if (counter > 0f && counter < 1f && tickTimer > 0.11f && score > 0)
            {
                tickTimer = 0f;
                PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
            }
            AnimateBurst(elapsed);
            if (!ready && elapsed >= popDuration)
            {
                ready = true;
                if (overlay != null) overlay.interactable = true;
                if (EventSystem.current != null && retryButton != null)
                    EventSystem.current.SetSelectedGameObject(retryButton.gameObject);
            }
            yield return null;
        }
        if (leaving) yield break;
        if (card != null) { card.localScale = cardScale; card.anchoredPosition = cardPosition; }
        if (scoreText != null) scoreText.text = score.ToString();
        if (bestText != null) bestText.text = best.ToString();
        AnimateBurst(10f);
        if (record) PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        else PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
    }

    private void AnimateBurst(float elapsed)
    {
        float t = Mathf.Clamp01(elapsed / 1.05f);
        float distance = 1f - Mathf.Pow(1f - t, 3f);
        for (int i = 0; i < starDestinations.Length; i++)
        {
            if (burstStars[i] == null) continue;
            burstStars[i].anchoredPosition = Vector2.Lerp(new Vector2(0f, 285f), starDestinations[i], distance);
            burstStars[i].localScale = starScales[i] * Mathf.Lerp(0.5f, 1.15f, distance);
            if (starGraphics[i] != null)
            {
                Color color = starColors[i];
                color.a *= Mathf.Sin(t * Mathf.PI);
                starGraphics[i].color = color;
            }
        }
    }

    private void Update()
    {
        if (!shown || leaving) return;
        float pulse = 1f + Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Time.unscaledTime * 2.7f)), 4f) * 0.035f;
        if (leftHeart != null) leftHeart.localScale = leftScale * pulse;
        if (rightHeart != null) rightHeart.localScale = rightScale * pulse;
        if (!ready) return;
        if (Input.GetKeyDown(KeyCode.R)) Retry();
        else if (Input.GetKeyDown(KeyCode.Escape)) BackToMenu();
    }

    public void Retry() { Navigate(SceneManager.GetActiveScene().name); }
    public void BackToMenu() { Navigate(mainMenuScene); }
    private void Navigate(string scene)
    {
        if (!ready || leaving) return;
        if (!Application.CanStreamedLevelBeLoaded(scene)) { Debug.LogError("Scene not enabled: " + scene, this); return; }
        leaving = true;
        if (overlay != null) overlay.interactable = false;
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        StartCoroutine(Leave(scene));
    }
    private IEnumerator Leave(string scene)
    {
        float elapsed = 0f;
        float alpha = overlay != null ? overlay.alpha : 1f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (overlay != null) overlay.alpha = alpha * (1f - Mathf.Clamp01(elapsed / transitionDuration));
            yield return null;
        }
        Time.timeScale = 1f;
        SceneManager.LoadScene(scene);
    }
    private static float EaseOutBack(float t)
    {
        float x = t - 1f;
        return 1f + 2.70158f * x * x * x + 1.70158f * x * x;
    }
    private void OnDisable() { StopAllCoroutines(); }
}
