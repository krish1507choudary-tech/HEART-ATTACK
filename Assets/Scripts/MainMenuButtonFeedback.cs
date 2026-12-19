using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[RequireComponent(typeof(Button), typeof(Image))]
public class MainMenuButtonFeedback : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler,
    IPointerDownHandler, IPointerUpHandler, ISelectHandler, IDeselectHandler
{
    public Image artwork;
    public Sprite normalSprite;
    public Sprite highlightedSprite;
    [Tooltip("Original hover animation frames, in Aseprite frame order.")]
    public Sprite[] hoverFrames = new Sprite[0];
    [Tooltip("Original frame durations in seconds, read from the existing Aseprite file.")]
    public float[] hoverFrameDurations = new float[0];
    [Min(0.01f)] public float fallbackFrameDuration = 0.1f;
    [Tooltip("Existing Aseprite asset to use for hover. No new art is generated.")]
    public string existingHoverAsset;
    [Range(1f, 1.15f)] public float hoverScale = 1.035f;
    [Range(0.85f, 1f)] public float pressedScale = 0.98f;
    [Min(1f)] public float animationSpeed = 14f;

    private Button button;
    private Vector3 baseScale;
    private bool hovered;
    private bool selected;
    private bool pressed;
    private bool wasActive;
    private int hoverFrame;
    private float hoverElapsed;

    private void Awake()
    {
        button = GetComponent<Button>();
        if (artwork == null) artwork = GetComponent<Image>();
        if (normalSprite == null && artwork != null) normalSprite = artwork.sprite;
        baseScale = transform.localScale;
#if UNITY_EDITOR
        ResolveExistingArt();
#endif
    }

    private void Update()
    {
        bool active = button != null && button.interactable && (hovered || selected);
        float target = pressed && active ? pressedScale : active ? hoverScale : 1f;
        transform.localScale = Vector3.Lerp(transform.localScale, baseScale * target,
            1f - Mathf.Exp(-animationSpeed * Time.unscaledDeltaTime));
        if (artwork != null)
        {
            if (active)
            {
                if (!wasActive) { hoverFrame = 0; hoverElapsed = 0f; }
                if (hoverFrames != null && hoverFrames.Length > 0)
                {
                    hoverElapsed += Time.unscaledDeltaTime;
                    while (hoverElapsed >= FrameDuration(hoverFrame))
                    {
                        hoverElapsed -= FrameDuration(hoverFrame);
                        hoverFrame = (hoverFrame + 1) % hoverFrames.Length;
                    }
                    artwork.sprite = hoverFrames[hoverFrame];
                }
                else artwork.sprite = highlightedSprite != null ? highlightedSprite : normalSprite;
            }
            else
            {
                hoverFrame = 0;
                hoverElapsed = 0f;
                artwork.sprite = normalSprite;
            }
            artwork.color = button != null && !button.interactable
                ? new Color(1f, 1f, 1f, 0.6f) : Color.white;
        }
        wasActive = active;
    }

    private float FrameDuration(int frame)
    {
        float duration = hoverFrameDurations != null && frame < hoverFrameDurations.Length
            ? hoverFrameDurations[frame] : fallbackFrameDuration;
        return Mathf.Max(0.01f, duration);
    }

    private void OnDisable()
    {
        wasActive = false;
        hovered = false;
        selected = false;
        pressed = false;
        hoverFrame = 0;
        hoverElapsed = 0f;
        if (artwork != null && normalSprite != null) artwork.sprite = normalSprite;
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        hovered = true;
        if (button != null && button.interactable)
        {
            PrototypeAudio.Play(PrototypeAudio.Cue.Warning);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(gameObject);
        }
    }
    public void OnPointerExit(PointerEventData eventData) { hovered = false; }
    public void OnPointerDown(PointerEventData eventData) { pressed = true; }
    public void OnPointerUp(PointerEventData eventData) { pressed = false; }
    public void OnSelect(BaseEventData eventData) { selected = true; }
    public void OnDeselect(BaseEventData eventData) { selected = false; pressed = false; }

#if UNITY_EDITOR
    private void OnValidate()
    {
        // Asset loading must wait until Unity finishes deserializing the scene.
        UnityEditor.EditorApplication.delayCall -= ResolveExistingArt;
        UnityEditor.EditorApplication.delayCall += ResolveExistingArt;
    }

    [ContextMenu("Refresh Existing Hover Artwork")]
    public void ResolveExistingArt()
    {
        if (this == null) return;
        if (string.IsNullOrEmpty(existingHoverAsset)) return;
        Object[] objects = UnityEditor.AssetDatabase.LoadAllAssetsAtPath(existingHoverAsset);
        var sprites = new System.Collections.Generic.List<Sprite>();
        foreach (Object asset in objects)
        {
            if (asset is Sprite sprite) sprites.Add(sprite);
        }
        if (sprites.Count == 0) return;
        sprites.Sort((a, b) =>
        {
            int order = SourceFrame(a).CompareTo(SourceFrame(b));
            return order != 0 ? order : string.CompareOrdinal(a.name, b.name);
        });
        float[] sourceDurations = ReadSourceDurations(existingHoverAsset);
        var durations = new float[sprites.Count];
        bool changed = hoverFrames == null || hoverFrames.Length != sprites.Count ||
            hoverFrameDurations == null || hoverFrameDurations.Length != sprites.Count;
        for (int i = 0; i < sprites.Count; i++)
        {
            int frame = SourceFrame(sprites[i]);
            durations[i] = frame < sourceDurations.Length ? sourceDurations[frame] : fallbackFrameDuration;
            if (!changed && (hoverFrames[i] != sprites[i] ||
                !Mathf.Approximately(hoverFrameDurations[i], durations[i]))) changed = true;
        }
        if (!changed && highlightedSprite == sprites[0]) return;
        hoverFrames = sprites.ToArray();
        hoverFrameDurations = durations;
        highlightedSprite = hoverFrames[0];
        UnityEditor.EditorUtility.SetDirty(this);
    }

    private static int SourceFrame(Sprite sprite)
    {
        int underscore = sprite.name.LastIndexOf('_');
        return underscore >= 0 && int.TryParse(sprite.name.Substring(underscore + 1), out int frame)
            ? Mathf.Max(0, frame) : 0;
    }

    private static float[] ReadSourceDurations(string path)
    {
        if (!System.IO.File.Exists(path)) return new float[0];
        byte[] bytes = System.IO.File.ReadAllBytes(path);
        if (bytes.Length < 128 || System.BitConverter.ToUInt16(bytes, 4) != 0xA5E0)
            return new float[0];
        int count = System.BitConverter.ToUInt16(bytes, 6);
        float defaultDuration = Mathf.Max(0.01f, System.BitConverter.ToUInt16(bytes, 16) / 1000f);
        var durations = new float[count];
        int position = 128;
        for (int i = 0; i < count; i++)
        {
            durations[i] = defaultDuration;
            if (position > bytes.Length - 16) continue;
            int size = System.BitConverter.ToInt32(bytes, position);
            if (size < 16 || size > bytes.Length - position) continue;
            int milliseconds = System.BitConverter.ToUInt16(bytes, position + 8);
            if (milliseconds > 0) durations[i] = milliseconds / 1000f;
            position += size;
        }
        return durations;
    }
#endif
}
