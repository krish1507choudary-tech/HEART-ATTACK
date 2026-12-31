using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>A result screen that keeps animating while gameplay is paused.</summary>
[DefaultExecutionOrder(10000)]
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

    public static void Open(GameObject panel, int score, float time)
    {
        var host = new GameObject("Results", typeof(RectTransform), typeof(Canvas),
            typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = host.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 32760;
        var scaler = host.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1280,720);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.Expand;
        var rect = (RectTransform)panel.transform;
        rect.SetParent(host.transform,false);
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = rect.offsetMax = Vector2.zero;
        rect.localScale = Vector3.one;
        panel.SetActive(true);
        panel.GetComponent<GameOverPresentation>().Show(score,time);
        Cursor.SetCursor(null,Vector2.zero,CursorMode.Auto);
        ShowPointer();
    }

    private static void ShowPointer()
    {
        if (Cursor.lockState != CursorLockMode.None) Cursor.lockState = CursorLockMode.None;
        if (!Cursor.visible) Cursor.visible = true;
    }

    private void LateUpdate()
    {
        if (shown && Application.isFocused) ShowPointer();
    }

    private static Color Ink(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

    private static void Place(RectTransform r, float x,float y,float w,float h)
    {
        r.anchorMin = r.anchorMax = r.pivot = Vector2.one*.5f;
        r.anchoredPosition3D = new Vector3(x,y,0);
        r.sizeDelta = new Vector2(w,h);
        r.localScale = Vector3.one;
        r.gameObject.SetActive(true);
    }

    private Image Block(string label,float x,float y,float w,float h,int rgb)
    {
        var im = new GameObject(label,typeof(RectTransform),typeof(Image)).GetComponent<Image>();
        im.transform.SetParent(card,false);
        Place(im.rectTransform,x,y,w,h);
        im.color = Ink(rgb);
        im.raycastTarget = false;
        return im;
    }

    private TMP_Text Label(string value,float x,float y,int size,int rgb,float width=680)
    {
        var label = new GameObject(value,typeof(RectTransform),typeof(TextMeshProUGUI)).GetComponent<TextMeshProUGUI>();
        label.transform.SetParent(card,false);
        Place(label.rectTransform,x,y,width,size*1.7f);
        label.font = scoreText.font;
        label.alignment = TextAlignmentOptions.Center;
        label.enableAutoSizing = true;
        label.fontSizeMin = 9;
        label.fontSizeMax = size;
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.color = Ink(rgb);
        label.raycastTarget = false;
        label.text = value;
        return label;
    }

    private void ActionButton(Button button,string caption,float x,int fill,int shadow,int text)
    {
        Block("Button depth",x,-172,296,68,shadow);
        Place((RectTransform)button.transform,x,-165,296,68);
        button.transform.SetAsLastSibling();
        foreach (Transform child in button.transform) child.gameObject.SetActive(false);
        var face = button.GetComponent<Image>();
        var feedback = button.GetComponent<MainMenuButtonFeedback>();
        if (feedback) feedback.enabled = false;
        face.sprite = null;
        face.type = Image.Type.Simple;
        face.color = Ink(fill);
        face.raycastTarget = true;
        button.transition = Selectable.Transition.ColorTint;
        var colors = ColorBlock.defaultColorBlock;
        colors.highlightedColor = new Color(1.25f,1.25f,1.25f);
        colors.pressedColor = new Color(.78f,.72f,.85f);
        colors.selectedColor = Color.white;
        colors.fadeDuration = .075f;
        button.colors = colors;
        var title = Label(caption,0,0,24,text,278);
        title.transform.SetParent(button.transform,false);
        Label(x<0 ? "[ R ]" : "[ ESC ]",x,-231,14,0xd2b7ef,220);
    }

    private void Layout()
    {
        var bg = GetComponent<Image>();
        bg.sprite = null;
        bg.color = new Color(.045f,.012f,.104f,.92f);
        foreach(Transform child in transform) if(child!=card) child.gameObject.SetActive(false);
        Place(card,0,0,780,560);
        foreach(Transform child in card) child.gameObject.SetActive(false);
        // Stepped edges, separate highlight and drop shadow.
        void Plate(float y,float w,float h,int color)
        {
            Block("Frame",0,y,w-28,h,color);
            Block("Frame",0,y,w,h-28,color);
        }
        Plate(-10,780,562,0x090619);
        Plate(0,780,562,0xf366b8);
        Plate(0,770,552,0x531d60);
        Plate(0,758,540,0x211035);
        Block("Top shine",0,277,730,4,0xffc6e8);
        for(int side=-1;side<=1;side+=2)
        {
            for(int k=0;k<3;k++)
            {
                float x = side*(122+k*38);
                Block("Heartbeat",x,216,k==1?6:34,k==1?44:5,0xfb529e);
            }
            Block("Pulse",side*257,216,94,5,0x984180);
            Block("Pulse",side*175,206,6,26,0xfb529e);
            Block("Divider",side*109,-43,3,72,0x643065);
        }
        foreach (var half in new[]{leftHeart,rightHeart})
        {
            Place(half,half==leftHeart?-9:9,214,138,126);
            half.SetAsLastSibling();
            half.GetComponent<Graphic>().raycastTarget = false;
        }
        Label("GAME OVER",0,100,64,0x971c68);
        Label("GAME OVER",0,106,64,0xffdfef);
        Block("Separator",0,40,636,3,0x643065);
        scoreText = Label("0",-218,-62,32,0xff80bd,204);
        bestText = Label("0",0,-62,32,0xffd57d,204);
        timeText = Label("00:00",218,-62,32,0xfdefff,204);
        Label("SCORE",-218,-9,16,0xd2b7ef,195);
        Label("BEST",0,-9,16,0xd2b7ef,195);
        Label("TIME",218,-9,16,0xd2b7ef,195);
        newBestBadge = Label("NEW BEST!",0,-105,14,0xffcf66).gameObject;
        ActionButton(retryButton,"RETRY",-161,0xff68ae,0xab2769,0x250d32);
        ActionButton(menuButton,"MAIN MENU",161,0x663e91,0x3d215d,0xfff1fa);
        foreach(var star in burstStars)
        {
            if (!star) continue;
            star.parent.gameObject.SetActive(true);
            star.parent.SetAsLastSibling();
            star.GetComponent<Graphic>().raycastTarget = false;
        }
    }

    private void Awake()
    {
        Layout();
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
                card.localScale = cardScale * Mathf.LerpUnclamped(0.69f, 1f, back);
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
            burstStars[i].anchoredPosition = Vector2.Lerp(new Vector2(0f, 214f), starDestinations[i], distance);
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
