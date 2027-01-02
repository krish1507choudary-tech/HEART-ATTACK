
using UnityEngine;

public class ShieldAbility : MonoBehaviour
{
    [Header("Shield Settings")]
    public GameObject shieldObject;

    [Tooltip("Maximum time the shield stays active")]
    public float shieldDuration = 5f;

    private float shieldTimer = 0f;
    public float RemainingFraction => shieldDuration > 0f
        ? Mathf.Clamp01(1f - shieldTimer / shieldDuration) : 0f;

    void Start()
    {
        shieldObject.SetActive(false);
    }

    void Update()
    {
        if (Input.GetKey(KeyCode.Space) &&
            shieldTimer < shieldDuration)
        {
            shieldObject.SetActive(true);
            shieldTimer += Time.deltaTime;
        }
        else
        {
            shieldObject.SetActive(false);
        }

        if (!Input.GetKey(KeyCode.Space))
        {
            shieldTimer = 0f;
        }
    }
}
