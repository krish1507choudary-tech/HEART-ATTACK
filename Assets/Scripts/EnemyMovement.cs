using System.Collections.Generic;
using UnityEngine;

public class EnemyMovement : MonoBehaviour
{
    public float moveSpeed = 3f;

    private const float ExitPadding = 1.5f;

    private readonly List<Collider2D> disabledColliders = new();
    private Transform heart;
    private Rigidbody2D rb;
    private bool isLeaving;
    private Vector2 exitPosition;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
    }

    private void OnEnable()
    {
        isLeaving = false;

        foreach (Collider2D enemyCollider in disabledColliders)
        {
            if (enemyCollider != null)
                enemyCollider.enabled = true;
        }

        disabledColliders.Clear();
    }

    private void Start()
    {
        GameObject heartObject = GameObject.Find("Heart");

        if (heartObject != null)
            heart = heartObject.transform;
        else
            Debug.LogError("Heart not found!");
    }

    public void LeaveScreen(Camera gameplayCamera)
    {
        if (isLeaving || rb == null || gameplayCamera == null)
            return;

        Vector2 position = rb.position;
        Vector2 direction = heart != null
            ? ((Vector2)heart.position - position).normalized
            : (Vector2)(-transform.right);

        // If the stick is already at the heart, keep its current heading.
        if (direction == Vector2.zero)
            direction = (Vector2)(-transform.right);

        float depth = gameplayCamera.WorldToViewportPoint(transform.position).z;

        Vector2 bottomLeft = gameplayCamera.ViewportToWorldPoint(
            new Vector3(0f, 0f, depth));
        Vector2 topRight = gameplayCamera.ViewportToWorldPoint(
            new Vector3(1f, 1f, depth));

        // Pick the screen corner farthest along the stick's heading.
        Vector2 farCorner = new Vector2(
            direction.x >= 0f ? topRight.x : bottomLeft.x,
            direction.y >= 0f ? topRight.y : bottomLeft.y);

        float distancePastScreen = Mathf.Max(
            0f, Vector2.Dot(farCorner - position, direction));

        exitPosition = position + direction * (distancePastScreen + ExitPadding);
        isLeaving = true;

        foreach (Collider2D enemyCollider in GetComponentsInChildren<Collider2D>())
        {
            if (enemyCollider.enabled)
            {
                disabledColliders.Add(enemyCollider);
                enemyCollider.enabled = false;
            }
        }
    }

    private void FixedUpdate()
    {
        if (rb == null)
            return;

        if (isLeaving && (rb.position - exitPosition).sqrMagnitude < 0.0001f)
        {
            if (EnemySpawner.Instance != null)
                EnemySpawner.Instance.ReturnEnemy(gameObject);
            else
                gameObject.SetActive(false);

            return;
        }

        if (!isLeaving && heart == null)
            return;

        Vector2 target = isLeaving ? exitPosition : (Vector2)heart.position;
        Vector2 direction = (target - rb.position).normalized;
        float angle = Mathf.Atan2(direction.y, direction.x) * Mathf.Rad2Deg;

        rb.MoveRotation(angle + 180f);

        float step = moveSpeed * Time.fixedDeltaTime;
        Vector2 nextPosition = isLeaving
            ? Vector2.MoveTowards(rb.position, exitPosition, step)
            : rb.position + direction * step;

        rb.MovePosition(nextPosition);
    }
}