using UnityEngine;
using TMPro;

public class ScoreManager : MonoBehaviour
{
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

        Debug.Log("Score: " + currentScore);
    }

    void UpdateScoreUI()
    {
        if (scoreNumberText != null)
        {
            scoreNumberText.text = currentScore.ToString();
        }
    }
}
