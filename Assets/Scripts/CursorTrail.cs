using UnityEngine;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// Small pink squares that fall from the mouse cursor, like in the web prototype.
/// Add this to ONE empty GameObject in your first scene. It survives scene changes.
public class CursorTrail : MonoBehaviour
{
    public Color color = new Color(1f, 0.61f, 0.89f);   // #ff9be8
    public float squareSize = 0.10f;       // size of each square in Unity units
    public float spawnPerSecond = 40f;     // how many squares appear per second
    public float lifetime = 0.4f;          // how long each square lives
    public float fallSpeed = 0.7f;         // units per second, downward
    public float spread = 0.12f;           // random spread around the cursor
    public int sortingOrder = 500;         // above everything

    class P { public Transform t; public SpriteRenderer sr; public float life; }
    static CursorTrail instance;
    P[] pool = new P[80];
    int next;
    float acc;
    Camera cam;

    void Awake()
    {
        if (instance != null) { Destroy(gameObject); return; }
        instance = this;
        DontDestroyOnLoad(gameObject);
    }

    void Start()
    {
        cam = Camera.main;

        var tex = new Texture2D(1, 1, TextureFormat.RGBA32, false);
        tex.filterMode = FilterMode.Point;
        tex.SetPixel(0, 0, Color.white);
        tex.Apply();
        Sprite sq = Sprite.Create(tex, new Rect(0, 0, 1, 1), new Vector2(0.5f, 0.5f), 1f);

        Shader sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Sprites/Default");
        var mat = new Material(sh);

        for (int i = 0; i < pool.Length; i++)
        {
            var go = new GameObject("TrailSquare");
            go.transform.SetParent(transform, false);
            var sr = go.AddComponent<SpriteRenderer>();
            sr.sprite = sq;
            sr.sharedMaterial = mat;
            sr.sortingOrder = sortingOrder;
            go.SetActive(false);
            pool[i] = new P { t = go.transform, sr = sr };
        }
    }

    void Update()
    {
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        float dt = Time.unscaledDeltaTime;     // keeps working even if the game is paused

        // Spawn new squares at the cursor
        if (GetPointer(out Vector2 sp))
        {
            Vector3 w = cam.ScreenToWorldPoint(new Vector3(sp.x, sp.y, Mathf.Abs(cam.transform.position.z)));
            acc += spawnPerSecond * dt;
            while (acc >= 1f)
            {
                acc -= 1f;
                var p = pool[next];
                next = (next + 1) % pool.Length;
                p.life = lifetime * Random.Range(0.7f, 1.1f);
                p.t.position = new Vector3(w.x + Random.Range(-spread, spread), w.y + Random.Range(-spread, spread) * 0.6f, 0f);
                p.t.localScale = Vector3.one * squareSize;
                p.sr.color = color;
                p.t.gameObject.SetActive(true);
            }
        }

        // Move and fade the active squares
        foreach (var p in pool)
        {
            if (!p.t.gameObject.activeSelf) continue;
            p.life -= dt;
            if (p.life <= 0f) { p.t.gameObject.SetActive(false); continue; }
            p.t.position += Vector3.down * fallSpeed * dt;
            Color c = color;
            c.a = Mathf.Clamp01(p.life * 2f);
            p.sr.color = c;
        }
    }

    static bool GetPointer(out Vector2 pos)
    {
#if ENABLE_INPUT_SYSTEM
        if (Mouse.current != null) { pos = Mouse.current.position.ReadValue(); return true; }
#else
        pos = Input.mousePosition; return true;
#endif
        pos = Vector2.zero;
        return false;
    }
}
