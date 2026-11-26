using UnityEngine;

/// Pastel pink/lavender background with soft glowing bokeh and twinkling,
/// rising stars. Fully procedural: no image assets needed.
/// Attach to an empty GameObject in a 2D scene with an Orthographic camera.
public class PastelBackground : MonoBehaviour
{
    [Header("Palette")]
    public bool nightMode = false;
    public Color dayTop = new Color(1f, 0.89f, 0.94f);        // #ffe3ef
    public Color dayBottom = new Color(0.914f, 0.847f, 1f);   // #e9d8ff
    public Color nightTop = new Color(0.227f, 0.078f, 0.271f);    // #3a1445
    public Color nightBottom = new Color(0.122f, 0.071f, 0.251f); // #1f1240

    [Header("Stars")]
    public int starCount = 46;
    public Vector2 starSize = new Vector2(0.08f, 0.22f);
    public Vector2 riseSpeed = new Vector2(0.05f, 0.25f);

    [Header("Sorting")]
    public int backgroundOrder = -100;

    Camera cam;
    Material unlit;
    Sprite gradientSprite, glowSprite, starSprite;
    Transform bg;
    Transform[] bokeh;
    SpriteRenderer[] bokehRenderers;
    float[] bokehPhase;

    class Star { public Transform t; public SpriteRenderer sr; public float phase, speed, size, rise, nx, ny; }
    Star[] stars;

    // bokeh: x, y (0-1 from top-left), radius (fraction of the smaller screen side)
    static readonly float[,] BokehData = { { .15f, .2f, .22f }, { .85f, .3f, .18f }, { .7f, .85f, .25f }, { .2f, .8f, .16f } };

    void Start()
    {
        cam = Camera.main;

        // Unlit material: Global Light 2D can no longer tint or darken the colors
        Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        unlit = new Material(sh);

        gradientSprite = MakeGradientSprite();
        glowSprite = MakeGlowSprite();
        starSprite = MakeStarSprite();

        bg = MakeObject("Gradient", gradientSprite, backgroundOrder, Color.white).transform;

        int n = BokehData.GetLength(0);
        bokeh = new Transform[n];
        bokehRenderers = new SpriteRenderer[n];
        bokehPhase = new float[n];
        for (int i = 0; i < n; i++)
        {
            var go = MakeObject("Bokeh" + i, glowSprite, backgroundOrder + 1, Color.white);
            bokeh[i] = go.transform;
            bokehRenderers[i] = go.GetComponent<SpriteRenderer>();
            bokehPhase[i] = Random.value * 6.28f;
        }

        stars = new Star[starCount];
        for (int i = 0; i < starCount; i++)
        {
            var go = MakeObject("Star" + i, starSprite, backgroundOrder + 2, Color.white);
            stars[i] = new Star
            {
                t = go.transform,
                sr = go.GetComponent<SpriteRenderer>(),
                phase = Random.value * 6.28f,
                speed = Random.Range(0.4f, 1.6f),
                size = Random.Range(starSize.x, starSize.y),
                rise = Random.Range(riseSpeed.x, riseSpeed.y),
                nx = Random.value,
                ny = Random.value
            };
        }
    }

    void LateUpdate()
    {
        if (cam == null) return;

        float h = cam.orthographicSize * 2f;
        float w = h * cam.aspect;
        float minSide = Mathf.Min(w, h);
        transform.position = new Vector3(cam.transform.position.x, cam.transform.position.y, 0f);

        // Gradient covers the whole camera view
        bg.localPosition = Vector3.zero;
        bg.localScale = new Vector3(w + 0.1f, h + 0.1f, 1f);
        ApplyGradientColors();

        // Bokeh: soft glowing circles that gently breathe and drift
        for (int i = 0; i < bokeh.Length; i++)
        {
            float px = (BokehData[i, 0] - 0.5f) * w + Mathf.Sin(Time.time * 0.2f + bokehPhase[i]) * 0.2f;
            float py = (0.5f - BokehData[i, 1]) * h + Mathf.Cos(Time.time * 0.15f + bokehPhase[i]) * 0.2f;
            float d = BokehData[i, 2] * minSide * 2f * (1f + 0.05f * Mathf.Sin(Time.time * 0.5f + bokehPhase[i]));
            bokeh[i].localPosition = new Vector3(px, py, 0f);
            bokeh[i].localScale = new Vector3(d, d, 1f);
            bokehRenderers[i].color = nightMode ? new Color(1f, 0.49f, 0.71f, 0.22f) : new Color(1f, 1f, 1f, 0.75f);
        }

        // Stars: twinkle, spin slowly and float upward
        Color sc = nightMode ? new Color(1f, 0.84f, 0.93f) : Color.white;
        foreach (var s in stars)
        {
            s.ny -= s.rise * Time.deltaTime / h; // moving up in screen space
            if (s.ny < -0.05f) { s.ny = 1.05f; s.nx = Random.value; }
            s.t.localPosition = new Vector3((s.nx - 0.5f) * w, (0.5f - s.ny) * h, 0f);

            float tw = 0.5f + 0.5f * Mathf.Sin(Time.time * s.speed * 2f + s.phase);
            sc.a = 0.25f + 0.6f * tw;
            s.sr.color = sc;
            float size = s.size * (0.6f + 0.5f * tw);
            s.t.localScale = new Vector3(size, size, 1f);
            s.t.localRotation = Quaternion.Euler(0, 0, Time.time * 12f + s.phase * 20f);
        }
    }

    // ---------- helpers ----------

    GameObject MakeObject(string name, Sprite sprite, int order, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(transform, false);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = sprite;
        sr.sortingOrder = order;
        sr.color = color;
        sr.sharedMaterial = unlit;
        return go;
    }

    Texture2D gradientTex;
    bool lastNight;

    Sprite MakeGradientSprite()
    {
        gradientTex = new Texture2D(128, 128, TextureFormat.RGBA32, false);
        gradientTex.wrapMode = TextureWrapMode.Clamp;
        gradientTex.filterMode = FilterMode.Bilinear;
        PaintGradient();
        lastNight = nightMode;
        return Sprite.Create(gradientTex, new Rect(0, 0, 128, 128), new Vector2(0.5f, 0.5f), 128f);
    }

    void PaintGradient()
    {
        Color top = nightMode ? nightTop : dayTop;
        Color bottom = nightMode ? nightBottom : dayBottom;
        for (int y = 0; y < 128; y++)
        {
            for (int x = 0; x < 128; x++)
            {
                float u = x / 127f;
                float v = 1f - y / 127f; // 0 at top of screen, 1 at bottom
                float t = Mathf.Clamp01(u * 0.3f + v * 0.7f); // diagonal blend
                gradientTex.SetPixel(x, y, Color.Lerp(top, bottom, t));
            }
        }
        gradientTex.Apply();
    }

    void ApplyGradientColors()
    {
        if (lastNight != nightMode) { PaintGradient(); lastNight = nightMode; }
    }

    static Sprite MakeGlowSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float dx = (x - size / 2f) / (size / 2f);
                float dy = (y - size / 2f) / (size / 2f);
                float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                float a = 1f - d; // linear falloff, like the web version
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }

    static Sprite MakeStarSprite()
    {
        const int size = 64;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = Mathf.Abs((x - size / 2f) / (size / 2f));
                float ny = Mathf.Abs((y - size / 2f) / (size / 2f));
                // 4-point star shape: |x|^0.5 + |y|^0.5 <= 1
                float val = Mathf.Sqrt(nx) + Mathf.Sqrt(ny);
                float a = Mathf.Clamp01((1f - val) * 4f);
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), size);
    }
}
