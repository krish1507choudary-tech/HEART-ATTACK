
using UnityEngine;

public class EnemyCollision : MonoBehaviour
{
    [Header("Audio")]
    public AudioClip wandHitSound;
    public AudioClip heartHitSound;

    [Header("Particles")]
    public ParticleSystem wandHitParticles;
    public ParticleSystem heartHitParticles;

    private bool hasHit = false;

    void OnEnable()
    {
        hasHit = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
            return;

        if (other.CompareTag("Wand"))
        {
            hasHit = true;

            Vector2 hitPoint =
                other.ClosestPoint(transform.position);

            if (wandHitSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    wandHitSound, hitPoint
                );
            }

            PlayParticlesAt(
                wandHitParticles, hitPoint
            );

            Debug.Log("Stick hit by Wand!");

            ReturnToPool();
        }
        else if (other.CompareTag("Heart"))
        {
            hasHit = true;

            Vector2 hitPoint =
                other.ClosestPoint(transform.position);

            if (heartHitSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    heartHitSound, hitPoint
                );
            }

            PlayParticlesAt(
                heartHitParticles, hitPoint
            );

            HeartHitEffect effect =
                other.GetComponent<HeartHitEffect>();

            if (effect == null)
            {
                effect = other.GetComponentInParent
                    <HeartHitEffect>();
            }

            if (effect != null)
                effect.PlayHitEffect();

            Debug.Log("Stick hit the Heart!");

            ReturnToPool();
        }
    }

    void PlayParticlesAt(
        ParticleSystem particlePrefab,
        Vector2 position)
    {
        if (particlePrefab == null)
            return;

        ParticleSystem particles = Instantiate(
            particlePrefab,
            position,
            Quaternion.identity
        );

        particles.Play();

        float duration =
            particles.main.duration +
            particles.main.startLifetime.constantMax +
            0.2f;

        Destroy(particles.gameObject, duration);
    }

    void ReturnToPool()
    {
        if (EnemySpawner.Instance != null)
        {
            EnemySpawner.Instance.ReturnEnemy(gameObject);
        }
        else
        {
            gameObject.SetActive(false);
        }
    }
}
