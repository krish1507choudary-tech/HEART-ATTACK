
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    public float moveSpeed = 3f;

    private Transform heart;
    private Rigidbody2D rb;

    void Start()
    {
        rb = GetComponent<Rigidbody2D>();

        GameObject heartObject = GameObject.Find("Heart");

        if (heartObject != null)
        {
            heart = heartObject.transform;
        }
        else
        {
            Debug.LogError("Heart not found!");
        }
    }

    void FixedUpdate()
    {
        if (heart == null || rb == null) return;

        Vector2 direction =
            ((Vector2)heart.position - rb.position).normalized;

        float angle = Mathf.Atan2(
            direction.y,
            direction.x
        ) * Mathf.Rad2Deg;

        rb.MoveRotation(angle + 180f);

        rb.MovePosition(
            rb.position +
            direction * moveSpeed * Time.fixedDeltaTime
        );
    }
}
