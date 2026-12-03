
using UnityEngine;

public class EnemyCollision : MonoBehaviour
{
    [Header("Audio")]
    public AudioClip wandHitSound;
    public AudioClip heartHitSound;

    [Header("Particles")]
    public ParticleSystem wandHitParticles;
    public ParticleSystem heartHitParticles;

    [Header("Score Popups")]
    public GameObject scorePopupPrefab;
    public Sprite plus10Sprite;
    public Sprite plus20Sprite;

    private bool hasHit = false;

    void OnEnable()
    {
        hasHit = false;
    }

    void OnTriggerEnter2D(Collider2D other)
    {
        if (hasHit)
            return;

        // WAND HIT = +10
        if (other.CompareTag("Wand"))
        {
            hasHit = true;

            Vector2 hitPoint =
                other.ClosestPoint(transform.position);

            if (ScoreManager.Instance != null)
                ScoreManager.Instance.AddScore(10);

            ShowScorePopup(plus10Sprite, hitPoint);

            if (wandHitSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    wandHitSound, hitPoint
                );
            }

            PlayParticlesAt(wandHitParticles, hitPoint);

            ReturnToPool();
        }

        // SHIELD HIT = +20
        else if (other.CompareTag("Shield"))
        {
            hasHit = true;

            Vector2 hitPoint =
                other.ClosestPoint(transform.position);

            if (ScoreManager.Instance != null)
                ScoreManager.Instance.AddScore(20);

            ShowScorePopup(plus20Sprite, hitPoint);

            if (wandHitSound != null)
            {
                AudioSource.PlayClipAtPoint(
                    wandHitSound, hitPoint
                );
            }

            PlayParticlesAt(wandHitParticles, hitPoint);

            ReturnToPool();
        }

        // HEART HIT = NO SCORE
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

            PlayParticlesAt(heartHitParticles, hitPoint);

            HeartHitEffect effect =
                other.GetComponent<HeartHitEffect>();

            if (effect == null)
            {
                effect = other.GetComponentInParent
                    <HeartHitEffect>();
            }

            if (effect != null)
            {
                effect.PlayHitEffect();
            }

            ReturnToPool();
        }
    }

    void ShowScorePopup(Sprite popupSprite, Vector2 position)
    {
        if (scorePopupPrefab == null || popupSprite == null)
            return;

        GameObject popup = Instantiate(
            scorePopupPrefab,
            position,
            Quaternion.identity
        );

        ScorePopup scorePopup =
            popup.GetComponent<ScorePopup>();

        if (scorePopup != null)
        {
            scorePopup.SetSprite(popupSprite);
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
