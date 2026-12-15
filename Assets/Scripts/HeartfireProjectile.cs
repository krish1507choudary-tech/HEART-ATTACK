using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class HeartfireProjectile : MonoBehaviour
{
    [Min(0.1f)] public float moveSpeed = 12f;
    [Min(1)] public int damage = 1;
    [Min(0.2f)] public float lifetime = 4f;
    public bool IsFlying { get; private set; }

    private Rigidbody2D body;
    private HeartfirePhase owner;
    private Vector2 direction;
    private bool playerShot;
    private float age;

    private void Awake() { body = GetComponent<Rigidbody2D>(); }

    public void Launch(HeartfirePhase phase, Vector3 position, Vector2 heading, bool fromPlayer)
    {
        owner = phase;
        direction = heading.sqrMagnitude > 0f ? heading.normalized : Vector2.up;
        playerShot = fromPlayer;
        age = 0f;
        IsFlying = true;
        transform.SetPositionAndRotation(position,
            Quaternion.Euler(0f, 0f, Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg));
        gameObject.SetActive(true);
        if (body == null) body = GetComponent<Rigidbody2D>();
        body.position = position;
        body.rotation = transform.eulerAngles.z;
    }

    private void FixedUpdate()
    {
        if (!IsFlying || owner == null || !owner.IsRunning) return;
        age += Time.fixedDeltaTime;
        Vector2 next = body.position + direction * (moveSpeed * Time.fixedDeltaTime);
        Rect bounds = owner.PlayBounds;
        if (age >= lifetime || next.x < bounds.xMin || next.x > bounds.xMax ||
            next.y < bounds.yMin || next.y > bounds.yMax)
        {
            Retire();
            return;
        }
        body.MovePosition(next);
    }

    private void OnTriggerEnter2D(Collider2D other)
    {
        if (!IsFlying || owner == null || !owner.IsRunning) return;
        if (playerShot)
        {
            HeartfireEnemy enemy = other.GetComponent<HeartfireEnemy>();
            if (enemy != null && enemy.IsAlive && enemy.Owner == owner)
            {
                enemy.TakeHit(damage);
                Retire();
                return;
            }
            HeartfireProjectile incoming = other.GetComponent<HeartfireProjectile>();
            if (incoming != null && incoming.IsFlying && !incoming.playerShot && incoming.owner == owner)
            {
                incoming.Retire();
                Retire();
                owner.InterceptedShot();
            }
        }
        else if (other.CompareTag("Heart") &&
                 other.GetComponentInParent<HeartHitEffect>() == owner.heartHealth)
        {
            owner.HitHeart();
            Retire();
        }
    }

    public void Retire()
    {
        IsFlying = false;
        gameObject.SetActive(false);
    }
}
