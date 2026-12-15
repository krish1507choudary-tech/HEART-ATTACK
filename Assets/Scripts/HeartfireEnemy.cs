using UnityEngine;

[RequireComponent(typeof(Rigidbody2D), typeof(BoxCollider2D))]
public class HeartfireEnemy : MonoBehaviour
{
    public SpriteRenderer heartSprite;
    public SpriteRenderer warningRing;
    [Min(1)] public int hitPoints = 4;
    [Min(0.2f)] public float firstShotDelay = 0.8f;
    [Min(0.3f)] public float fireInterval = 1f;
    [Min(0.1f)] public float warningDuration = 0.45f;

    public bool IsAlive { get; private set; }
    public HeartfirePhase Owner { get; private set; }
    private int health;
    private float fireTimer;
    private float hitFlash;
    private bool warned;

    public void Activate(HeartfirePhase phase)
    {
        Owner = phase;
        health = hitPoints;
        fireTimer = firstShotDelay;
        hitFlash = 0f;
        warned = false;
        IsAlive = true;
        if (heartSprite != null) heartSprite.color = Color.white;
        gameObject.SetActive(true);
    }

    private void Update()
    {
        if (!IsAlive || Owner == null || !Owner.IsRunning || Time.timeScale == 0f) return;
        fireTimer -= Time.deltaTime;
        hitFlash = Mathf.Max(0f, hitFlash - Time.deltaTime);
        if (heartSprite != null)
            heartSprite.color = hitFlash > 0f ? new Color(1f, 0.5f, 0.75f) : Color.white;
        if (warningRing != null)
        {
            float progress = 1f - Mathf.Clamp01(fireTimer / warningDuration);
            warningRing.color = Color.Lerp(new Color(0.8f, 0.45f, 0.9f, 0.15f),
                new Color(1f, 0.85f, 0.96f, 0.9f), progress);
        }
        if (!warned && fireTimer <= warningDuration)
        {
            warned = true;
            PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
        }
        if (fireTimer <= 0f)
        {
            Owner.FireEnemyBullet(transform.position);
            fireTimer = fireInterval;
            warned = false;
        }
    }

    public void TakeHit(int damage)
    {
        if (!IsAlive || Owner == null || !Owner.IsRunning) return;
        health -= damage;
        hitFlash = 0.1f;
        if (health <= 0)
        {
            Owner.EnemyDefeated();
            Retire();
        }
        else PrototypeAudio.Play(PrototypeAudio.Cue.Bounce);
    }

    public void Retire()
    {
        IsAlive = false;
        gameObject.SetActive(false);
    }
}
