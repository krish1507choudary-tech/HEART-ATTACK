
using UnityEngine;

public class BlackHeartMovement : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 3f;

    [Header("Bounce")]
    public float bounceSpeed = 7f;
    public float bounceDuration = 0.4f;

    private Transform heart;
    private Rigidbody2D rb;

    private float bounceTimer;
    private Vector2 bounceDirection;
    private bool isBouncing;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        GameObject heartObject = GameObject.Find("Heart");

        if (heartObject != null)
            heart = heartObject.transform;
        else
            Debug.LogError("Heart not found!");
    }

    void FixedUpdate()
    {
        if (heart == null || rb == null)
            return;

        if (isBouncing)
        {
            rb.MovePosition(
                rb.position +
                bounceDirection * bounceSpeed *
                Time.fixedDeltaTime
            );

            bounceTimer -= Time.fixedDeltaTime;

            if (bounceTimer <= 0f)
                isBouncing = false;

            return;
        }

        Vector2 direction =
            ((Vector2)heart.position - rb.position).normalized;

        float angle = Mathf.Atan2(
            direction.y, direction.x
        ) * Mathf.Rad2Deg;

        rb.MoveRotation(angle + 180f);

        rb.MovePosition(
            rb.position + direction *
            moveSpeed * Time.fixedDeltaTime
        );
    }

    public void BounceBack()
    {
        if (heart == null)
            return;

        bounceDirection =
            (rb.position - (Vector2)heart.position).normalized;

        bounceTimer = bounceDuration;
        isBouncing = true;
    }
}
