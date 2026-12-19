using UnityEngine;
using UnityEngine.UI;

/// <summary>Subtle animation of existing, manually placed menu artwork.</summary>
public class MainMenuAmbientMotion : MonoBehaviour
{
    public Vector2 floatAmplitude = new Vector2(0f, 9f);
    [Min(0f)] public float floatSpeed = 0.6f;
    [Range(0f, 0.15f)] public float scalePulse = 0f;
    [Min(0f)] public float pulseSpeed = 1.4f;
    public float rotationSpeed;
    public float phaseOffset;
    [Range(0f, 0.8f)] public float alphaPulse;

    private RectTransform rect;
    private Vector2 startPosition;
    private Vector3 startScale;
    private Quaternion startRotation;
    private Graphic graphic;
    private Color startColor;
    private float elapsed;

    private void Awake()
    {
        rect = GetComponent<RectTransform>();
        if (rect != null) startPosition = rect.anchoredPosition;
        startScale = transform.localScale;
        startRotation = transform.localRotation;
        graphic = GetComponent<Graphic>();
        if (graphic != null) startColor = graphic.color;
    }

    private void Update()
    {
        elapsed += Time.unscaledDeltaTime;
        float t = elapsed + phaseOffset;
        if (rect != null)
            rect.anchoredPosition = startPosition + new Vector2(
                Mathf.Sin(t * floatSpeed * 0.73f) * floatAmplitude.x,
                Mathf.Sin(t * floatSpeed) * floatAmplitude.y);
        float beat = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(t * pulseSpeed)), 4f);
        transform.localScale = startScale * (1f + beat * scalePulse);
        transform.localRotation = startRotation * Quaternion.Euler(0f, 0f, elapsed * rotationSpeed);
        if (graphic != null && alphaPulse > 0f)
        {
            Color c = startColor;
            c.a *= 1f - alphaPulse * (0.5f + 0.5f * Mathf.Sin(t * pulseSpeed));
            graphic.color = c;
        }
    }
}
