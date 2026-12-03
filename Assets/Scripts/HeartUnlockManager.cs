
using UnityEngine;

public class HeartUnlockManager : MonoBehaviour
{
    [Header("Unlock Settings")]
    public int unlockScore = 90;

    [Header("Circle")]
    public GameObject protectionCircle;

    [Header("Particle Effect")]
    public ParticleSystem circleDisappearEffect;

    private bool heartUnlocked = false;
    [Header("Unlock Message")]
    public GameObject heartUnlockedText;
    [Header("Wand")]
    public GameObject wandObject;

    void Update()
    {
        if (heartUnlocked)
            return;

        if (ScoreManager.Instance != null &&
            GetCurrentScore() >= unlockScore)
        {
            UnlockHeart();
        }
    }

    int GetCurrentScore()
    {
        return ScoreManager.Instance.CurrentScore;
    }

    void UnlockHeart()
    {
        heartUnlocked = true;

        if (circleDisappearEffect != null)
        {
            ParticleSystem effect = Instantiate(
                circleDisappearEffect,
                protectionCircle.transform.position,
                Quaternion.identity
            );

            effect.Play();
        }

        if (heartUnlockedText != null)
            heartUnlockedText.SetActive(true);

        if (protectionCircle != null)
            protectionCircle.SetActive(false);

        if (wandObject != null)
            wandObject.SetActive(false);

        Debug.Log("HEART UNLOCKED!");
    }
}
