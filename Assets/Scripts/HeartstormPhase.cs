using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Free dodging against wide cannons and crossing spears.</summary>
public class HeartstormPhase : MonoBehaviour
{
    [Header("Authored Scene Objects")]
    public Transform heart;
    public HeartHitEffect heartHealth;
    public HeartMouseControl normalMouseMovement;
    public GameObject arena;
    public GameObject phaseTitle;
    public Transform boundsMin;
    public Transform boundsMax;
    public HeartstormAttack[] cannons;
    public HeartstormAttack[] spears;

    [Header("Encounter")]
    [Min(3f)] public float duration = 14f;
    [Min(0.5f)] public float cannonInterval = 1.65f;
    [Min(0.5f)] public float spearInterval = 1.8f;
    [Min(1f)] public float heartMoveSpeed = 9f;
    [Min(0f)] public float hitGracePeriod = 0.8f;
    [Min(0)] public int cannonDodgePoints = 25;
    [Min(0)] public int spearDodgePoints = 10;

    public bool IsRunning { get; private set; }
    public Rect PlayBounds => Rect.MinMaxRect(boundsMin.position.x, boundsMin.position.y,
        boundsMax.position.x, boundsMax.position.y);
    private Camera gameplayCamera;
    private HeartTrail trail;
    private float hitTimer;
    private int cannonIndex;
    private int spearIndex;
    private readonly List<Collider2D> overlaps = new List<Collider2D>();

    private void Awake()
    {
        gameplayCamera = Camera.main;
        if (arena != null) arena.SetActive(false);
        if (phaseTitle != null) phaseTitle.SetActive(false);
    }

    public IEnumerator Play()
    {
        if (!Configured()) { Debug.LogError("Heartstorm needs its saved heart, bounds and attack objects.", this); yield break; }
        if (normalMouseMovement != null) normalMouseMovement.enabled = false;
        IsRunning = true;
        hitTimer = 0f;
        cannonIndex = 0;
        spearIndex = 0;
        arena.SetActive(true);
        PrepareFaces();
        if (phaseTitle != null) phaseTitle.SetActive(true);
        trail = heart.GetComponent<HeartTrail>();
        if (trail != null) trail.Emitting = true;
        foreach (HeartstormAttack attack in cannons) attack.ResetAttack();
        foreach (HeartstormAttack attack in spears) attack.ResetAttack();
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        float elapsed = 0f, cannonTimer = 1.1f, spearTimer = 2f;
        while (Alive() && (elapsed < duration || AttacksActive()))
        {
            elapsed += Time.deltaTime;
            if (phaseTitle != null && elapsed > 1.8f) phaseTitle.SetActive(false);
            if (elapsed < duration)
            {
                cannonTimer -= Time.deltaTime;
                spearTimer -= Time.deltaTime;
                if (cannonTimer <= 0f) { StartNext(cannons, ref cannonIndex); cannonTimer = cannonInterval; }
                if (spearTimer <= 0f) { StartNext(spears, ref spearIndex); spearTimer = spearInterval; }
            }
            yield return null;
        }
        Finish();
    }

    private bool Configured()
    {
        if (heart == null || heartHealth == null || arena == null || gameplayCamera == null ||
            boundsMin == null || boundsMax == null || cannons == null || cannons.Length == 0 ||
            spears == null || spears.Length == 0) return false;
        foreach (HeartstormAttack attack in cannons) if (attack == null || !attack.Configured()) return false;
        foreach (HeartstormAttack attack in spears) if (attack == null || !attack.Configured()) return false;
        return true;
    }

    private void Update()
    {
        if (!IsRunning || !Alive() || Time.timeScale == 0f) return;
        hitTimer = Mathf.Max(0f, hitTimer - Time.deltaTime);
        Vector3 pointer = gameplayCamera.ScreenToWorldPoint(new Vector3(Input.mousePosition.x,
            Input.mousePosition.y, gameplayCamera.WorldToScreenPoint(heart.position).z));
        Rect area = PlayBounds;
        pointer.x = Mathf.Clamp(pointer.x, area.xMin + 0.7f, area.xMax - 0.7f);
        pointer.y = Mathf.Clamp(pointer.y, area.yMin + 0.7f, area.yMax - 0.7f);
        pointer.z = heart.position.z;
        heart.position = Vector3.Lerp(heart.position, pointer, 1f - Mathf.Exp(-heartMoveSpeed * Time.deltaTime));
        UpdateFaces();
    }

    private SpriteRenderer[] faces;
    private Sprite idleFace, chargedFace;

    private void PrepareFaces()
    {
        if (faces != null) return;
        idleFace = MakeFace(false);
        chargedFace = MakeFace(true);
        faces = new SpriteRenderer[cannons.Length];
        for (int i = 0; i < cannons.Length; i++)
        {
            var body = cannons[i].transform.Find("Existing Black Heart");
            if (!body) continue;
            faces[i] = body.GetComponent<SpriteRenderer>();
            faces[i].sprite = idleFace;
            body.localScale = Vector3.one;
        }
    }

    private void UpdateFaces()
    {
        for (int i = 0; i < faces.Length; i++)
        {
            if (!faces[i]) continue;
            bool hot = cannons[i].Charging;
            faces[i].sprite = hot ? chargedFace : idleFace;
            float beat = Mathf.Sin(Time.time * (hot ? 14f : 3f) + i);
            float scale = (hot ? 1.09f : 1f) + beat * (hot ? .06f : .018f);
            faces[i].transform.localScale = Vector3.one * scale;
        }
    }

    // Mirror one half of the pixel art. The violet rim turns gold before a beam fires.
    private static Sprite MakeFace(bool hot)
    {
        string[] rows = {
            "...rrrrr...", "..rhhhhhr..", ".rhwwvvvhr.", "rhwwvbbbbhr",
            "rhwvbbbbbbv", "rhvbbbbbbbb", "rvbbbbbbbbb", "rvbbbeebbbb",
            "rvbbbeeeebb", ".rvbbbewebb", "..rvbbbeebb", "...rvbbbbbb",
            "....rvbbbbb", ".....rvbbbb", "......rvbbb", ".......rvbb",
            "........rvv", ".........rr", "..........r"
        };
        var tex = new Texture2D(21, rows.Length, TextureFormat.RGBA32, false)
            { filterMode = FilterMode.Point, wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < rows.Length; y++)
        for (int x = 0; x < 21; x++)
        {
            Color32 c = rows[y][Mathf.Min(x, 20 - x)] switch
            {
                'r' => hot ? new Color32(255,205,72,255) : new Color32(193,106,255,255),
                'h' => hot ? new Color32(255,113,43,255) : new Color32(112,64,178,255),
                'v' => new Color32(53,24,91,255),
                'b' => new Color32(11,5,24,255),
                'e' => hot ? new Color32(255,244,145,255) : new Color32(255,38,111,255),
                'w' => new Color32(255,237,255,255),
                _ => new Color32(0,0,0,0)
            };
            tex.SetPixel(x, rows.Length - 1 - y, c);
        }
        tex.Apply(false, true);
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(.5f,.5f), 18f, 0, SpriteMeshType.FullRect);
    }

    private void OnDestroy()
    {
        foreach (var face in new[] { idleFace, chargedFace })
            if (face) { Destroy(face.texture); Destroy(face); }
    }

    private void StartNext(HeartstormAttack[] attacks, ref int index)
    {
        for (int i = 0; i < attacks.Length; i++)
        {
            HeartstormAttack attack = attacks[index++ % attacks.Length];
            if (attack.IsBusy) continue;
            attack.Begin(this, heart.position);
            return;
        }
    }

    private bool AttacksActive()
    {
        foreach (HeartstormAttack attack in cannons) if (attack.IsBusy) return true;
        foreach (HeartstormAttack attack in spears) if (attack.IsBusy) return true;
        return false;
    }

    public bool TouchesHeart(Vector2 center, Vector2 size, float angle)
    {
        overlaps.Clear();
        Physics2D.OverlapBox(center, size, angle, new ContactFilter2D { useTriggers = true }, overlaps);
        foreach (Collider2D hit in overlaps)
            if (hit.CompareTag("Heart") && hit.GetComponentInParent<HeartHitEffect>() == heartHealth) return true;
        return false;
    }

    public void HitHeart()
    {
        if (!IsRunning || !Alive() || hitTimer > 0f) return;
        hitTimer = hitGracePeriod;
        heartHealth.PlayHitEffect();
    }

    public void Dodged(bool spear)
    {
        if (!IsRunning || !Alive()) return;
        if (ScoreManager.Instance != null) ScoreManager.Instance.AddScore(spear ? spearDodgePoints : cannonDodgePoints);
        PrototypeAudio.Play(PrototypeAudio.Cue.Dodge);
    }

    private bool Alive() { return heartHealth != null && heartHealth.RemainingLives > 0; }
    private void Finish()
    {
        IsRunning = false;
        if (cannons != null) foreach (HeartstormAttack attack in cannons) if (attack != null) attack.ResetAttack();
        if (spears != null) foreach (HeartstormAttack attack in spears) if (attack != null) attack.ResetAttack();
        if (trail != null) { trail.Emitting = false; trail.Clear(); }
        if (phaseTitle != null) phaseTitle.SetActive(false);
        if (arena != null) arena.SetActive(false);
    }
    private void OnDisable() { Finish(); }
}
