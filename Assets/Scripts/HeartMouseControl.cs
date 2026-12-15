
using UnityEngine;

public class HeartMouseControl : MonoBehaviour
{
    [Header("Movement")]
    public float moveSpeed = 8f;

    private Camera mainCamera;
    private HeartTrail heartTrail;

    void Awake()
    {
        mainCamera = Camera.main;
        heartTrail = GetComponent<HeartTrail>();
        if (heartTrail == null)
            heartTrail = gameObject.AddComponent<HeartTrail>();
    }

    void OnEnable()
    {
        if (heartTrail != null)
            heartTrail.Emitting = true;
    }

    void OnDisable()
    {
        if (heartTrail == null) return;
        heartTrail.Emitting = false;
        heartTrail.Clear();
    }

    void Update()
    {
        if (mainCamera == null)
            return;

        Vector3 mousePosition = Input.mousePosition;

        Vector3 targetPosition =
            mainCamera.ScreenToWorldPoint(
                new Vector3(
                    mousePosition.x,
                    mousePosition.y,
                    -mainCamera.transform.position.z
                )
            );

        targetPosition.z = transform.position.z;

        transform.position = Vector3.Lerp(
            transform.position,
            targetPosition,
            moveSpeed * Time.deltaTime
        );
    }
}
