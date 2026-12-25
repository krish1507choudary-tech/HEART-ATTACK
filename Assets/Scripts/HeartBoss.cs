using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(SpriteRenderer))]
[AddComponentMenu("Heart Attack/Heart Boss")]
public sealed class HeartBoss : MonoBehaviour
{
    public const int WaveCount = 5;
    public string displayName;
    public Color accent = Color.white;
    public string[] hitTaunts;
    public SpriteRenderer artwork;
    [Min(0)] public int victoryPoints = 2000;
    [Tooltip("The five saved wave objects in play order.")]
    public HeartBossWave[] waves = new HeartBossWave[WaveCount];

    public bool Configured()
    {
        if (artwork == null || artwork.sprite == null || string.IsNullOrWhiteSpace(displayName)
            || waves == null || waves.Length != WaveCount) return false;
        for (int i = 0; i < waves.Length; i++)
        {
            if (waves[i] == null || waves[i].transform.parent != transform) return false;
            for (int j = 0; j < i; j++)
                if (waves[i] == waves[j]) return false;
        }
        return true;
    }

    public int TotalHealth
    {
        get
        {
            int sum = 0;
            foreach (HeartBossWave wave in waves) sum += wave.Health;
            return sum;
        }
    }

    public void SelectWave(int index)
    {
        for (int i = 0; i < waves.Length; i++)
            waves[i].gameObject.SetActive(i == index);
    }
}
