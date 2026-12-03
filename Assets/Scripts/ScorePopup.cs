
using UnityEngine;

public class ScorePopup : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 1.5f;
    public float lifeTime = 0.8f;

    private float timer;
    private SpriteRenderer spriteRenderer;

    void Awake()
    {
        spriteRenderer = GetComponent<SpriteRenderer>();
    }

    public void SetSprite(Sprite sprite)
    {
        if (spriteRenderer != null)
        {
            spriteRenderer.sprite = sprite;
        }
    }

    void Update()
    {
        transform.position +=
            Vector3.up * moveSpeed * Time.deltaTime;

        timer += Time.deltaTime;

        if (timer >= lifeTime)
        {
            Destroy(gameObject);
        }
    }
}
