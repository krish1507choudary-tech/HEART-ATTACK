using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
    // Keep the active campaign's awards together. Shards are a separate currency.
    public const int Beam = 15, Pulse = 5, Enemy = 15, Intercept = 5;
    public const int Cannon = 15, Spear = 5;
    public const int BossHit = 1, WaveClear = 60, PerfectWave = 25, Shard = 10;
    public const int FinalRhythm = 250;
    public static int BossVictory(int index) => 250 + 100 * index;

    public static ScoreManager Instance;

    [Header("Score UI")]
    public TMP_Text scoreNumberText;

    private int currentScore = 0;
    public int CurrentScore => currentScore;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        UpdateScoreUI();
    }

    public void AddScore(int amount)
    {
        currentScore += amount;
        UpdateScoreUI();

    }

    void UpdateScoreUI()
    {
        if (scoreNumberText != null)
        {
            scoreNumberText.text = currentScore.ToString();
        }
    }
}
