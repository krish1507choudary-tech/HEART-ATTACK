using UnityEngine;
using UnityEngine.UI;

[RequireComponent(typeof(Image))]
public class MainMenuHeartAnimation : MonoBehaviour
{
    [Tooltip("Existing frames from Animation/HeartBeat.png, in order.")]
    public Sprite[] frames;
    [Min(0.1f)] public float framesPerSecond = 8f;
    private Image image;
    private float elapsed;

    private void Awake() { image = GetComponent<Image>(); }

    private void Update()
    {
        if (image == null || frames == null || frames.Length == 0) return;
        elapsed += Time.unscaledDeltaTime;
        image.sprite = frames[Mathf.FloorToInt(elapsed * framesPerSecond) % frames.Length];
    }
}
