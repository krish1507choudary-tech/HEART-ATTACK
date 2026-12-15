
using UnityEngine;

public class BlackHeartCollision : MonoBehaviour
{
    [Header("Audio")]
    public AudioClip hitSound;

    [Header("Particles")]
    public ParticleSystem hitParticles;

    [Header("Score Popup")]
    public GameObject scorePopupPrefab;
    public Sprite plus10Sprite;

    private int wandHits = 0;
    private bool canHitWand = true;
    private bool destroyed = false;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (destroyed)
            return;

        // WAND HIT
        if (other.CompareTag("Wand") && canHitWand)
        {
            canHitWand = false;
            wandHits++;
            PrototypeAudio.Play(wandHits == 1
                ? PrototypeAudio.Cue.Bounce : PrototypeAudio.Cue.Block);

            PlayHitEffects(other);

            if (wandHits == 1)
            {
                BlackHeartMovement movement =
                    GetComponent<BlackHeartMovement>();

                if (movement != null)
                    movement.BounceBack();

                Debug.Log("Black Heart first hit! No score.");
            }
            else
            {
                GiveScore();
                Debug.Log("Black Heart destroyed! +10");
                DestroyBlackHeart();
            }
        }

        // SHIELD HIT
        else if (other.CompareTag("Shield"))
        {
            PrototypeAudio.Play(PrototypeAudio.Cue.Shield);
            PlayHitEffects(other);
            GiveScore();

            Debug.Log("Black Heart destroyed by Shield! +10");
            DestroyBlackHeart();
        }

        // MAIN HEART HIT
        else if (other.CompareTag("Heart"))
        {
            HeartHitEffect effect =
                other.GetComponent<HeartHitEffect>();

            if (effect == null)
                effect = other.GetComponentInParent<HeartHitEffect>();

            if (effect != null)
            {
                // Remove two lives
                effect.PlayHitEffect();
                effect.PlayHitEffect();
            }

            Debug.Log("Black Heart hit! Lost 2 lives.");

            DestroyBlackHeart();
        }
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.CompareTag("Wand"))
        {
            canHitWand = true;
        }
    }

    void PlayHitEffects(Collider2D other)
    {
        Vector2 hitPoint =
            other.ClosestPoint(transform.position);

        if (hitParticles != null)
        {
            ParticleSystem particles = Instantiate(
                hitParticles,
                hitPoint,
                Quaternion.identity
            );

            particles.Play();

            float duration =
                particles.main.duration +
                particles.main.startLifetime.constantMax +
                0.2f;

            Destroy(particles.gameObject, duration);
        }
    }

    void GiveScore()
    {
        if (ScoreManager.Instance != null)
            ScoreManager.Instance.AddScore(10);

        if (scorePopupPrefab != null && plus10Sprite != null)
        {
            GameObject popup = Instantiate(
                scorePopupPrefab,
                transform.position,
                Quaternion.identity
            );

            ScorePopup scorePopup =
                popup.GetComponent<ScorePopup>();

            if (scorePopup != null)
                scorePopup.SetSprite(plus10Sprite);
        }
    }

    void DestroyBlackHeart()
    {
        destroyed = true;
        Destroy(gameObject);
    }
}
