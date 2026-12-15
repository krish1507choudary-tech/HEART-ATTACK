using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class HeartstringsProjectile : MonoBehaviour
{
    [Min(0.1f)] public float moveSpeed = 9.5f;
    public SpriteRenderer spriteRenderer;
    public bool IsFlying { get; private set; }

    private Rigidbody2D body;
    private BoxCollider2D hitbox;
    private HeartstringsPhase owner;
    private float exitX;
    private float direction;

    private void Awake()
    {
        body = GetComponent<Rigidbody2D>();
        hitbox = GetComponent<BoxCollider2D>();
        if (spriteRenderer == null) spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void Launch(HeartstringsPhase phase, Vector3 position, float exit, bool fromLeft)
    {
        owner = phase;
        exitX = exit;
        direction = fromLeft ? 1f : -1f;
        transform.position = position;
        transform.rotation = Quaternion.identity;
        if (spriteRenderer != null) spriteRenderer.flipX = !fromLeft;
        IsFlying = true;
        gameObject.SetActive(true);
        if (body == null) body = GetComponent<Rigidbody2D>();
        if (hitbox == null) hitbox = GetComponent<BoxCollider2D>();
        hitbox.offset = new Vector2(Mathf.Abs(hitbox.offset.x) * direction, hitbox.offset.y);
        body.position = position;
    }

    private void FixedUpdate()
    {
        if (!IsFlying || owner == null || !owner.IsRunning) return;
        Vector2 next = body.position + Vector2.right * (direction * moveSpeed * Time.fixedDeltaTime);
        if (direction > 0f ? next.x >= exitX : next.x <= exitX)
        {
            owner.DodgedPulse();
            Retire();
            return;
        }
        body.MovePosition(next);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsFlying || owner == null || !other.CompareTag("Heart")) return;
        if (other.GetComponentInParent<HeartHitEffect>() != owner.heartHealth) return;
        owner.HitHeart();
        Retire();
    }

    public void Retire()
    {
        IsFlying = false;
        gameObject.SetActive(false);
    }
}
