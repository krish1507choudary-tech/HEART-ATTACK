
using UnityEngine;

public class BlackHeartSpawner : MonoBehaviour
{
    [Header("Black Heart")]
    public GameObject blackHeartPrefab;

    [Header("Spawn Gap")]
    public float minimumSpawnGap = 12f;
    public float maximumSpawnGap = 18f;

    private Camera mainCamera;
    private float spawnTimer;
    private float nextSpawnTime;

    private const float SPAWN_DISTANCE = 1.5f;

    void Start()
    {
        mainCamera = Camera.main;
        SetNextSpawnTime();
    }

    void Update()
    {
        if (blackHeartPrefab == null || mainCamera == null)
            return;

        spawnTimer += Time.deltaTime;

        if (spawnTimer >= nextSpawnTime)
        {
            SpawnBlackHeart();

            spawnTimer = 0f;
            SetNextSpawnTime();
        }
    }

    void SetNextSpawnTime()
    {
        nextSpawnTime = Random.Range(
            minimumSpawnGap,
            maximumSpawnGap
        );
    }

    void SpawnBlackHeart()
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

        Instantiate(
            blackHeartPrefab,
            spawnPosition,
            Quaternion.identity
        );

        Debug.Log("Black Heart spawned!");
    }
}
