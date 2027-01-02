using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

[DefaultExecutionOrder(-400)]
[DisallowMultipleComponent]
public sealed class HeartStory : MonoBehaviour
{
    [System.Serializable]
    public class Memory
    {
        public string title;
        [Range(0, 5)] public int illustration;
        [TextArea] public string first, second;
        public Memory(string name, int picture, string a, string b)
        {
            title = name;
            illustration = picture;
            first = a;
            second = b;
        }
    }

    [Header("One Last Beat")]
    [TextArea] public string[] opening = {
        "Lia? It's Mom. I'm right here.",
        "Squeeze my hand if you can hear me.",
        "Deep inside a fading heart, a little light wakes.",
        "You are that light. Keep her heart beating."
    };
    public Memory[] memories = {
        new Memory("The bracelet", 1, "I tied your bracelet twice. You made me promise it would never come off.",
            "You tugged the thread twice. Our secret way of saying 'I'm here.'"),
        new Memory("The race", 2, "Pip always got a head start. You said it was only fair.",
            "He's got four legs, Mom. It takes longer to get them ready!"),
        new Memory("The wish", 3, "You took so long to make a wish that wax dripped onto the strawberries.",
            "Later, you whispered it to me. 'Another whole day like today.'"),
        new Memory("The drawing", 4, "You drew a heart over our house, bigger than the roof.",
            "That's where all the days go, you told me. So we can keep them."),
        new Memory("Two little tugs", 0, "Back at Lia's bedside, her mother gives the red thread two little tugs.",
            "Now you remember. You're the wish Lia made that night. One more day.")
    };
    [TextArea] public string[] morning = { "Mom...?", "I'm here, Lia. I'm here.", "I felt you tug." };
    [Header("Screen")]
    public CanvasGroup screen;
    public RawImage picture;
    public Image shade, heart, thread, flash;
    public Image[] sparks;
    public TMP_Text section, speaker, words, prompt, hint;
    public AudioSource pulse;

    public bool Showing { get; private set; }
    bool skip, next;
    float previousScale, start;
    AudioClip beat, flatline;
    FilterMode gameplayFilter;
    Texture2D pixelSheet;

    void PrepareCutscenes()
    {
        section.gameObject.SetActive(false);
        hint.gameObject.SetActive(false);
        screen.transform.Find("Chapter strip")?.gameObject.SetActive(false);
        foreach (var star in sparks) if (star) star.gameObject.SetActive(false);

        var score = ScoreManager.Instance;
        if (score && score.scoreNumberText)
        {
            foreach (var label in new[] { speaker, words, prompt })
            {
                label.font = score.scoreNumberText.font;
                label.fontStyle = FontStyles.Normal;
                label.characterSpacing = 0;
                label.enableAutoSizing = true;
                label.fontSizeMin = 12;
            }
            // Dogica's default baseline step is only 0.75 em. Leave room for descenders.
            words.lineSpacing = 60f;
            words.rectTransform.anchoredPosition += Vector2.down * 7f;
            words.fontSizeMax = 23;
            speaker.fontSizeMax = 17;
            prompt.fontSizeMax = 14;
        }

        var player = FindAnyObjectByType<HeartHitEffect>();
        if (player && player.heartRenderer && player.heartRenderer.sprite)
        {
            heart.sprite = player.heartRenderer.sprite;
            pixelSheet = heart.sprite.texture;
        }
    }

    void Start()
    {
        if (!screen || !picture || !picture.texture) return;
        PrepareCutscenes();
        beat = Sound(false);
        flatline = Sound(true);
        StartCoroutine(Show(-1));
    }

    static AudioClip Sound(bool flat)
    {
        const int rate = 24000;
        float[] data = new float[flat ? rate : rate / 2];
        for (int i = 0; i < data.Length; i++)
        {
            float t = (float)i / rate;
            if (flat)
                data[i] = .085f * Mathf.Sin(2 * Mathf.PI * 780 * t) *
                    Mathf.Clamp01(t * 100) * Mathf.Clamp01((1 - t) * 6);
            else
                for (int j = 0; j < 2; j++)
                {
                    float u = t - j * .16f;
                    if (u >= 0) data[i] += (.65f - j * .21f) * Mathf.Exp(-19 * u) *
                        Mathf.Sin(2 * Mathf.PI * (72 * u + .67f * (1 - Mathf.Exp(-33 * u))));
                }
        }
        var clip = AudioClip.Create(flat ? "Stillness" : "Two beats", data.Length, 1, rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    void Update()
    {
        if (!Showing) return;
        if (Input.GetKeyDown(KeyCode.Escape)) skip = true;
        if (Time.unscaledTime - start > .22f &&
            (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return) ||
            Input.GetMouseButtonDown(0) || Input.GetKeyDown(KeyCode.Z))) next = true;
    }

    void Release()
    {
        if (!Showing) return;
        if (pixelSheet) pixelSheet.filterMode = gameplayFilter;
        Showing = false;
        skip = true;
        if (pulse) pulse.Stop();
        if (screen) screen.gameObject.SetActive(false);
        Time.timeScale = previousScale;
    }

    void OnDisable()
    {
        Release();
        StopAllCoroutines();
    }

    void OnDestroy()
    {

        if (beat) Destroy(beat);
        if (flatline) Destroy(flatline);
    }

    // Runs on this object so disabling Story also cancels a memory in progress.
    public IEnumerator AfterVictory(int index)
    {
        if (!isActiveAndEnabled || !screen || Showing || index < 0 || index >= memories.Length) yield break;
        StartCoroutine(Show(index));
        while (Showing) yield return null;
    }

    void SetArt(int tile, bool night)
    {
        var tex = picture.texture;
        float w = tex.width * .5f - 6, h = tex.height / 3f - 6;
        float aspect = (float)Screen.width / Mathf.Max(1, Screen.height);
        float width = Mathf.Min(w, h * aspect), height = Mathf.Min(h, w / aspect);
        picture.uvRect = new Rect((tile % 2 + .5f) * .5f - width / tex.width / 2,
            1 - (tile / 2 + .5f) / 3 - height / tex.height / 2, width / tex.width, height / tex.height);
        picture.color = night ? new Color(.21f,.16f,.33f,1) : Color.white;
        heart.enabled = thread.enabled = night;
    }

    void Animate(float seconds, float inward = 0)
    {
        if (!heart.enabled) return;
        float throb = Mathf.Pow(Mathf.Max(0, Mathf.Cos(seconds * 6.283f)), 8);
        heart.rectTransform.localScale = Vector3.one * (1 + throb * .13f + inward * .15f);
    }

    IEnumerator Page(string label, string content, string action = "SPACE   /   CONTINUE", float wait = .22f, float duration = float.PositiveInfinity)
    {
        if (skip) yield break;
        speaker.text = label;
        words.text = content;
        prompt.text = "";
        start = Time.unscaledTime;
        next = false;
        while (!skip)
        {
            float elapsed = Time.unscaledTime - start;
            Animate(elapsed);
            if (elapsed >= wait)
            {
                prompt.text = action;
                if (next || elapsed >= duration) break;
            }
            else next = false;
            yield return null;
        }
        next = false;
    }

    IEnumerator Gift()
    {
        SetArt(0, true);

        heart.color = new Color(.62f,.5f,.6f,1);
        pulse.PlayOneShot(flatline);
        yield return Page("THE GUARDIAN", "Give Lia your last beat, and your light will go out.",
            "SPACE   /   GIVE YOUR LAST BEAT", 1.55f);
        if (skip) yield break;
        prompt.text = speaker.text = words.text = "";
        int count = 0;
        for (float u = 0; u < 3.9f && !skip; u += Time.unscaledDeltaTime)
        {
            float pull = Mathf.SmoothStep(0, 1, u / 1.65f);
            Animate(u, pull);
            heart.color = Color.Lerp(new Color(.62f,.5f,.6f,1), Color.white, pull);
            if (count < 3 && u >= 1.65f + count * .8f) { pulse.PlayOneShot(beat); count++; }
            flash.color = new Color(1f, .9f, .83f, Mathf.Clamp01((u - 3.35f) * 2));
            yield return null;
        }
        if (skip) yield break;
        SetArt(5, false);

        for (float u = 0; u < .55f && !skip; u += Time.unscaledDeltaTime)
        {
            flash.color = new Color(1f,.9f,.83f,1-u/.55f);
            yield return null;
        }
        flash.color = Color.clear;
        for (int j = 0; j < morning.Length && !skip; j++)
            yield return Page(j == 1 ? "MOM" : "LIA", morning[j]);
        if (skip) yield break;
        picture.color = new Color(.45f,.32f,.52f,1);

        pulse.PlayOneShot(beat);

        yield return Page("EVERY BEAT IS WORTH FIGHTING FOR", "Two little tugs. Then two more in reply.",
            "SPACE   /   MAIN MENU", duration: 4f);
    }

    IEnumerator Show(int index)
    {
        if (Showing || !isActiveAndEnabled) yield break;
        Showing = true;
        // Point sampling only while the enlarged sprite is on screen.
        if (pixelSheet)
        {
            gameplayFilter = pixelSheet.filterMode;
            pixelSheet.filterMode = FilterMode.Point;
        }
        previousScale = Time.timeScale;
        Time.timeScale = 0f;
        skip = next = false;
        try
        {
            screen.gameObject.SetActive(true);
            screen.alpha = 1;
            flash.color = Color.clear;
            heart.color = Color.white;

            if (index < 0)
            {

                for (int j = 0; j < opening.Length && !skip; j++)
                {
                    SetArt(0, j >= 2);
                    pulse.PlayOneShot(beat);
                    yield return Page(j < 2 ? "MOM" : "THE GUARDIAN", opening[j],
                        j == opening.Length-1 ? "SPACE   /   PROTECT HER HEART" : "SPACE   /   CONTINUE");
                }
            }
            else
            {
                Memory memory = memories[index];
                SetArt(memory.illustration, false);

                pulse.PlayOneShot(beat);
                yield return Page(memory.title.ToUpperInvariant(), memory.first);
                yield return Page(memory.title.ToUpperInvariant(), memory.second);
                if (index == memories.Length - 1)
                {
                    if (!skip) yield return Gift();
                    // Keep combat paused through the transition, including when Esc skips the finale.
                    for (float t = 0; t < .45f; t += Time.unscaledDeltaTime)
                    {
                        flash.color = new Color(0, 0, 0, t / .45f);
                        yield return null;
                    }
                    flash.color = Color.black;
                    previousScale = 1f;
                    yield return SceneManager.LoadSceneAsync("Main Menu");
                    yield break;
                }
            }
            if (!skip)
            {
                for (float f = 0; f < .32f; f += Time.unscaledDeltaTime)
                {
                    screen.alpha = 1 - f/.32f;
                    yield return null;
                }
            }
            yield return null;
        }
        finally { Release(); }
    }
}
