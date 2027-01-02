using UnityEngine;

/// <summary>One editable, reusable cannon or crossing spear slot.</summary>
public class HeartstormAttack : MonoBehaviour
{
    public bool movingSpear;
    public Transform aimPivot;
    public Transform muzzle;
    public SpriteRenderer warningEdgeA;
    public SpriteRenderer warningEdgeB;
    public SpriteRenderer attackSprite;
    public SpriteRenderer chargeGlow;
    [Min(0.3f)] public float warningDuration = 1.05f;
    [Min(0.1f)] public float beamDuration = 0.6f;
    [Min(0.1f)] public float beamWidth = 1.15f;
    [Min(0.05f)] public float warningRailHeight = 0.15f;
    [Min(0.5f)] public float spearSpeed = 6f;
    public Vector2 spearHitbox = new Vector2(1.2f, 0.16f);
    public bool IsBusy { get; private set; }

    public bool Charging => IsBusy && !movingSpear && !firing;

    private HeartstormPhase owner;
    private Vector2 origin, direction, center;
    private float length, angle, timer, travelled;
    private bool firing, touched;
    private Vector3 originalScale;
    private Quaternion originalRotation;
    private Vector3 originalPosition;
    private bool cached;
    private Animator animator;
    private static readonly Color Pink = new Color(1f, 0.35f, 0.75f, 1f);

    private void Awake() { Cache(); }
    private void Cache()
    {
        if (cached || attackSprite == null) return;
        originalScale = attackSprite.transform.localScale;
        originalRotation = attackSprite.transform.localRotation;
        originalPosition = attackSprite.transform.localPosition;
        animator = attackSprite.GetComponent<Animator>();
        cached = true;
    }
    public bool Configured()
    {
        return aimPivot != null && muzzle != null && warningEdgeA != null &&
            warningEdgeB != null && attackSprite != null;
    }

    public void Begin(HeartstormPhase phase, Vector3 target)
    {
        Cache();
        owner = phase;
        Vector2 heading = (Vector2)(target - aimPivot.position);
        direction = heading.sqrMagnitude > 0.001f ? heading.normalized : Vector2.down;
        angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;
        aimPivot.rotation = Quaternion.Euler(0f, 0f, angle);
        origin = muzzle.position;
        // Keep a very close target in front of the ray rather than behind the muzzle.
        if (Vector2.Dot((Vector2)target - origin, direction) < 0.25f)
            origin = aimPivot.position;
        Rect bounds = phase.PlayBounds;
        length = RayLength(bounds, origin, direction);
        center = origin + direction * (length * 0.5f);
        timer = travelled = 0f;
        touched = firing = false;
        IsBusy = true;
        SetRail(warningEdgeA, 1f);
        SetRail(warningEdgeB, -1f);
        attackSprite.gameObject.SetActive(false);
        PrototypeAudio.Play(movingSpear ? PrototypeAudio.Cue.Tension : PrototypeAudio.Cue.Charge);
    }

    public static float RayLength(Rect bounds, Vector2 origin, Vector2 direction)
    {
        float tx = Mathf.Abs(direction.x) > 0.0001f
            ? ((direction.x > 0f ? bounds.xMax : bounds.xMin) - origin.x) / direction.x : float.PositiveInfinity;
        float ty = Mathf.Abs(direction.y) > 0.0001f
            ? ((direction.y > 0f ? bounds.yMax : bounds.yMin) - origin.y) / direction.y : float.PositiveInfinity;
        return Mathf.Max(0.5f, Mathf.Min(tx, ty) + 0.25f);
    }

    private void SetRail(SpriteRenderer rail, float side)
    {
        float width = movingSpear ? spearHitbox.y + 0.12f : beamWidth;
        Vector2 normal = new Vector2(-direction.y, direction.x);
        Vector2 position = center + normal * (width * 0.5f * side);
        Bounds b = rail.sprite.bounds;
        Vector3 scale = new Vector3(length / b.size.x, warningRailHeight / b.size.y, 1f);
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle);
        rail.transform.localScale = scale;
        rail.transform.SetPositionAndRotation((Vector3)position - rotation * Vector3.Scale(b.center, scale), rotation);
        rail.color = Pink;
        rail.gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!IsBusy || owner == null || !owner.IsRunning || Time.timeScale == 0f) return;
        timer += Time.deltaTime;
        if (!firing)
        {
            Color color = Color.Lerp(Pink, Color.white, Mathf.Clamp01(timer / warningDuration));
            warningEdgeA.color = warningEdgeB.color = color;
            if (chargeGlow != null) chargeGlow.color = new Color(1f, 0.4f, 0.8f, 0.15f + 0.45f * Mathf.Clamp01(timer / warningDuration));
            if (timer < warningDuration) return;
            firing = true;
            timer = 0f;
            warningEdgeA.gameObject.SetActive(false);
            warningEdgeB.gameObject.SetActive(false);
            attackSprite.gameObject.SetActive(true);
            attackSprite.color = Color.white;
            if (animator != null) { animator.Rebind(); animator.Update(0f); }
            PrototypeAudio.Play(movingSpear ? PrototypeAudio.Cue.Spear : PrototypeAudio.Cue.HeavyRay);
        }
        if (movingSpear)
        {
            travelled += spearSpeed * Time.deltaTime;
            attackSprite.transform.position = origin + direction * travelled;
            attackSprite.transform.rotation = Quaternion.Euler(0f, 0f, angle + 180f);
            if (!touched && owner.TouchesHeart(attackSprite.bounds.center, spearHitbox, angle)) Contact();
            if (travelled > length + 1f) Complete();
        }
        else
        {
            if (!touched && owner.TouchesHeart(center, new Vector2(length, beamWidth), angle)) Contact();
            if (timer >= beamDuration) Complete();
        }
    }

    private void LateUpdate()
    {
        if (!IsBusy || !firing || movingSpear || attackSprite.sprite == null) return;
        Bounds b = attackSprite.sprite.bounds;
        Vector3 scale = new Vector3(beamWidth / b.size.x, length / b.size.y, 1f);
        Quaternion rotation = Quaternion.Euler(0f, 0f, angle - 90f);
        attackSprite.transform.localScale = scale;
        attackSprite.transform.SetPositionAndRotation((Vector3)center - rotation * Vector3.Scale(b.center, scale), rotation);
    }

    private void Contact() { touched = true; owner.HitHeart(); }
    private void Complete()
    {
        if (!touched) owner.Dodged(movingSpear);
        ResetAttack();
    }
    public void ResetAttack()
    {
        Cache();
        IsBusy = firing = false;
        if (warningEdgeA != null) warningEdgeA.gameObject.SetActive(false);
        if (warningEdgeB != null) warningEdgeB.gameObject.SetActive(false);
        if (attackSprite != null)
        {
            attackSprite.gameObject.SetActive(false);
            if (cached)
            {
                attackSprite.transform.localPosition = originalPosition;
                attackSprite.transform.localRotation = originalRotation;
                attackSprite.transform.localScale = originalScale;
            }
        }
        if (chargeGlow != null) chargeGlow.color = new Color(1f, 0.4f, 0.8f, 0.12f);
    }
}
