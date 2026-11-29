
using UnityEngine;
using System.Collections.Generic;

public class EnemySpawner : MonoBehaviour
{
    public static EnemySpawner Instance;

    [Header("Enemy")]
    public GameObject enemyPrefab;

    [Header("Spawn Settings")]
    public float spawnInterval = 0.7f;
    public float spawnDistance = 1.5f;

    [Header("Difficulty")]
    public float minimumSpawnInterval = 0.2f;
    public float difficultyIncrease = 0.02f;

    // Object Pool Settings
    private const int INITIAL_POOL_SIZE = 20;
    private const int MAX_POOL_SIZE = 100;

    private Camera mainCamera;
    private float timer;

    private Queue<GameObject> inactiveEnemies =
        new Queue<GameObject>();

    private int totalCreated = 0;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        mainCamera = Camera.main;
        timer = spawnInterval;

        for (int i = 0; i < INITIAL_POOL_SIZE; i++)
        {
            CreateEnemy();
        }
    }

    void Update()
    {
        if (enemyPrefab == null || mainCamera == null)
            return;

        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            SpawnEnemy();

            spawnInterval = Mathf.Max(
                minimumSpawnInterval,
                spawnInterval - difficultyIncrease
            );

            timer = spawnInterval;
        }
    }

    void CreateEnemy()
    {
        if (totalCreated >= MAX_POOL_SIZE)
            return;

        GameObject enemy = Instantiate(
            enemyPrefab,
            transform.position,
            Quaternion.identity
        );

        enemy.SetActive(false);
        inactiveEnemies.Enqueue(enemy);

        totalCreated++;
    }

    public GameObject GetEnemy(Vector2 position)
    {
        if (inactiveEnemies.Count == 0)
        {
            CreateEnemy();
        }

        if (inactiveEnemies.Count == 0)
            return null;

        GameObject enemy = inactiveEnemies.Dequeue();

        enemy.transform.position = position;
        enemy.transform.rotation = Quaternion.identity;

        enemy.SetActive(true);

        return enemy;
    }

    public void ReturnEnemy(GameObject enemy)
    {
        if (enemy == null || !enemy.activeSelf)
            return;

        enemy.SetActive(false);
        inactiveEnemies.Enqueue(enemy);
    }

    void SpawnEnemy()
    {
        float zDistance =
            -mainCamera.transform.position.z;

        Vector3 bottomLeft =
            mainCamera.ViewportToWorldPoint(
                new Vector3(0, 0, zDistance)
            );

        Vector3 topRight =
            mainCamera.ViewportToWorldPoint(
                new Vector3(1, 1, zDistance)
            );

        float x = Random.Range(
            bottomLeft.x, topRight.x
        );

        float y = Random.Range(
            bottomLeft.y, topRight.y
        );

        Vector2 spawnPosition;

        int side = Random.Range(0, 4);

        switch (side)
        {
            case 0:
                spawnPosition = new Vector2(
                    x, topRight.y + spawnDistance
                );
                break;

            case 1:
                spawnPosition = new Vector2(
                    x, bottomLeft.y - spawnDistance
                );
                break;

            case 2:
                spawnPosition = new Vector2(
                    bottomLeft.x - spawnDistance, y
                );
                break;

            default:
                spawnPosition = new Vector2(
                    topRight.x + spawnDistance, y
                );
                break;
        }

        GetEnemy(spawnPosition);
    }
}
