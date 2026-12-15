using UnityEngine;

/// <summary>Pooled, fading copies of the moving heart, like the HTML prototype.</summary>
public class HeartTrail : MonoBehaviour
{
    [SerializeField, Min(0.01f)] private float spawnInterval = 0.025f;
    [SerializeField, Min(0.05f)] private float lifetime = 0.3f;
    [SerializeField, Range(0f, 1f)] private float opacity = 0.12f;

    private const int PoolSize = 20;
    private readonly SpriteRenderer[] echoes = new SpriteRenderer[PoolSize];
    private readonly float[] ages = new float[PoolSize];
    private readonly Vector3[] scales = new Vector3[PoolSize];
    private SpriteRenderer heart;
    private GameObject root;
    private int next;
    private float timer;
    private Vector3 previousPosition;

    public bool Emitting { get; set; }

    private void Awake()
    {
        heart = GetComponent<SpriteRenderer>();
        if (heart == null) heart = GetComponentInChildren<SpriteRenderer>();
        if (heart == null) { enabled = false; return; }

        root = new GameObject("Heart Trail Echoes");
        for (int i = 0; i < PoolSize; i++)
        {
            GameObject echo = new GameObject("Heart Echo");
            echo.transform.SetParent(root.transform, false);
            echoes[i] = echo.AddComponent<SpriteRenderer>();
            echoes[i].sharedMaterial = heart.sharedMaterial;
            echoes[i].sortingLayerID = heart.sortingLayerID;
            echoes[i].sortingOrder = heart.sortingOrder - 1;
            echo.SetActive(false);
        }
        previousPosition = heart.transform.position;
    }

    private void LateUpdate()
    {
        if (heart == null) return;
        float dt = Time.deltaTime;
        for (int i = 0; i < PoolSize; i++)
        {
            if (!echoes[i].gameObject.activeSelf) continue;
            ages[i] += dt;
            float remaining = 1f - ages[i] / lifetime;
            if (remaining <= 0f) { echoes[i].gameObject.SetActive(false); continue; }
            echoes[i].color = new Color(1f, 0.55f, 0.75f, opacity * remaining);
            echoes[i].transform.localScale = scales[i] * Mathf.Lerp(0.45f, 0.65f, remaining);
        }

        timer += dt;
        if (Emitting && dt > 0f && timer >= spawnInterval &&
            (heart.transform.position - previousPosition).sqrMagnitude > 0.00001f)
        {
            timer = 0f;
            SpriteRenderer echo = echoes[next];
            echo.sprite = heart.sprite;
            echo.flipX = heart.flipX;
            echo.flipY = heart.flipY;
            echo.transform.SetPositionAndRotation(heart.transform.position, heart.transform.rotation);
            scales[next] = heart.transform.lossyScale;
            echo.transform.localScale = scales[next] * 0.65f;
            echo.color = new Color(1f, 0.55f, 0.75f, opacity);
            ages[next] = 0f;
            echo.gameObject.SetActive(true);
            next = (next + 1) % PoolSize;
        }
        previousPosition = heart.transform.position;
    }

    public void Clear()
    {
        timer = 0f;
        for (int i = 0; i < PoolSize; i++)
            if (echoes[i] != null) echoes[i].gameObject.SetActive(false);
        if (heart != null) previousPosition = heart.transform.position;
    }

    private void OnDisable() { Clear(); }
    private void OnDestroy() { if (root != null) Destroy(root); }
}
