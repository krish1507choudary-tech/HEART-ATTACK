
using UnityEngine;
using System.Collections.Generic;

public class EnemySpawner : MonoBehaviour
{
    public static EnemySpawner Instance;

    [Header("Enemy")]
    public GameObject enemyPrefab;

    [Header("Difficulty")]
    public float minimumSpeed = 2f;
    public float mediumSpeed = 3f;
    public float highSpeed = 4f;

    public float mediumSpeedAfter = 60f;
    public float highSpeedAfter = 120f;

    [Header("Direction Difficulty")]
    public float secondDirectionAfter = 30f;
    public float thirdDirectionAfter = 60f;
    public float fourthDirectionAfter = 90f;

    // Fixed Spawn Settings
    private const float SPAWN_INTERVAL = 0.7f;
    private const float MINIMUM_SPAWN_INTERVAL = 0.2f;
    private const float SPAWN_INTERVAL_DECREASE = 0.005f;
    private const float SPAWN_DISTANCE = 1.5f;

    // Object Pool Settings
    private const int INITIAL_POOL_SIZE = 20;
    private const int MAX_POOL_SIZE = 100;

    private Camera mainCamera;
    private float timer;
    private float elapsedTime;
    private float currentSpawnInterval;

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

        currentSpawnInterval = SPAWN_INTERVAL;
        timer = currentSpawnInterval;

        for (int i = 0; i < INITIAL_POOL_SIZE; i++)
        {
            CreateEnemy();
        }
    }

    void Update()
    {
        if (enemyPrefab == null || mainCamera == null)
            return;

        elapsedTime += Time.deltaTime;

        currentSpawnInterval = Mathf.Max(
            MINIMUM_SPAWN_INTERVAL,
            currentSpawnInterval -
            SPAWN_INTERVAL_DECREASE * Time.deltaTime
        );

        timer -= Time.deltaTime;

        if (timer <= 0f)
        {
            SpawnEnemy();
            timer = currentSpawnInterval;
        }
    }

    float GetCurrentSpeed()
    {
        if (elapsedTime >= highSpeedAfter)
            return highSpeed;

        if (elapsedTime >= mediumSpeedAfter)
            return mediumSpeed;

        return minimumSpeed;
    }

    int GetAvailableDirections()
    {
        if (elapsedTime >= fourthDirectionAfter)
            return 4;

        if (elapsedTime >= thirdDirectionAfter)
            return 3;

        if (elapsedTime >= secondDirectionAfter)
            return 2;

        return 1;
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
            CreateEnemy();

        if (inactiveEnemies.Count == 0)
            return null;

        GameObject enemy = inactiveEnemies.Dequeue();

        enemy.transform.position = position;
        enemy.transform.rotation = Quaternion.identity;

        EnemyMovement movement =
            enemy.GetComponent<EnemyMovement>();

        if (movement != null)
            movement.moveSpeed = GetCurrentSpeed();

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
        float zDistance = -mainCamera.transform.position.z;

        Vector3 bottomLeft =
            mainCamera.ViewportToWorldPoint(
                new Vector3(0, 0, zDistance)
            );

        Vector3 topRight =
            mainCamera.ViewportToWorldPoint(
                new Vector3(1, 1, zDistance)
            );

        float x = Random.Range(bottomLeft.x, topRight.x);
        float y = Random.Range(bottomLeft.y, topRight.y);

        Vector2 spawnPosition;

        int side = Random.Range(0, GetAvailableDirections());

        switch (side)
        {
            case 0:
                spawnPosition = new Vector2(
                    x, topRight.y + SPAWN_DISTANCE
                );
                break;

            case 1:
                spawnPosition = new Vector2(
                    topRight.x + SPAWN_DISTANCE, y
                );
                break;

            case 2:
                spawnPosition = new Vector2(
                    x, bottomLeft.y - SPAWN_DISTANCE
                );
                break;

            default:
                spawnPosition = new Vector2(
                    bottomLeft.x - SPAWN_DISTANCE, y
                );
                break;
        }

        GetEnemy(spawnPosition);
    }
}
