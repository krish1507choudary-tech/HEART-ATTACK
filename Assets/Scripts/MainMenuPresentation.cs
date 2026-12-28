using System.Collections;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>Menu behavior. All artwork and layout are saved scene objects.</summary>
public class MainMenuPresentation : MonoBehaviour
{
    public string gameplayScene = "Main Scene";
    public Button playButton;
    public Button quitButton;
    public CanvasGroup menuCanvas;
    [Min(0.05f)] public float transitionDuration = 0.3f;

    private bool loading;

    [SerializeField] private Image[] trailPixels = new Image[0];
    private int nextPixel;
    private Vector2 previous;
    private float nextEmission;
    private const float Lifetime = 0.4f;

    private void LateUpdate()
    {
        // Keep the menu pointer free even after clicks or a Game view focus change.
        if (!Application.isFocused || SceneManager.GetActiveScene() != gameObject.scene) return;
        if (!Cursor.visible || Cursor.lockState != CursorLockMode.None)
            ShowMenuCursor();

        if (trailPixels.Length == 0) return;
        float dt = Time.unscaledDeltaTime;
        foreach (Image pixel in trailPixels)
        {
            if (!pixel || pixel.color.a <= 0f) continue;
            Color tint = pixel.color;
            tint.a = Mathf.Max(0f, tint.a - dt / Lifetime);
            pixel.color = tint;
            pixel.rectTransform.anchoredPosition += Vector2.down * (90f * dt);
            pixel.rectTransform.localScale = Vector3.one * tint.a;
        }

#if ENABLE_INPUT_SYSTEM
        var mouse = UnityEngine.InputSystem.Mouse.current;
        if (mouse == null) return;
        Vector2 point = mouse.position.ReadValue();
#else
        Vector2 point = Input.mousePosition;
#endif
        if ((point - previous).sqrMagnitude < 4f || Time.unscaledTime < nextEmission) return;
        previous = point;
        nextEmission = Time.unscaledTime + 0.025f;
        Image dot = trailPixels[nextPixel];
        nextPixel = (nextPixel + 1) % trailPixels.Length;
        if (!dot || !dot.canvas) return;
        Canvas canvas = dot.canvas.rootCanvas;
        Camera cam = canvas.renderMode == RenderMode.ScreenSpaceOverlay ? null : canvas.worldCamera;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(
            (RectTransform)dot.transform.parent, point, cam, out Vector2 local)) return;
        dot.rectTransform.anchoredPosition = local + Vector2.down * 12f;
        dot.rectTransform.localScale = Vector3.one;
        Color color = dot.color;
        color.a = 1f;
        dot.color = color;
    }


    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        ShowMenuCursor();
        if (menuCanvas != null) menuCanvas.alpha = 0f;
        StartCoroutine(RevealMenu());
        if (EventSystem.current != null && playButton != null)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    private void OnApplicationFocus(bool focused)
    {
        if (focused && isActiveAndEnabled) ShowMenuCursor();
    }

    private static void ShowMenuCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private IEnumerator RevealMenu()
    {
        float elapsed = 0f;
        while (elapsed < transitionDuration && !loading)
        {
            elapsed += Time.unscaledDeltaTime;
            if (menuCanvas != null)
                menuCanvas.alpha = Mathf.SmoothStep(0f, 1f, elapsed / transitionDuration);
            yield return null;
        }
        if (!loading && menuCanvas != null) menuCanvas.alpha = 1f;
    }

    public void PlayGame()
    {
        if (loading) return;
        if (!Application.CanStreamedLevelBeLoaded(gameplayScene))
        {
            Debug.LogError("Add " + gameplayScene + " to Build Settings before playing.", this);
            return;
        }
        loading = true;
        if (playButton != null) playButton.interactable = false;
        if (quitButton != null) quitButton.interactable = false;
        PrototypeAudio.Play(PrototypeAudio.Cue.Unlock);
        StartCoroutine(EnterGame());
    }

    private IEnumerator EnterGame()
    {
        float elapsed = 0f;
        float initialAlpha = menuCanvas != null ? menuCanvas.alpha : 1f;
        while (elapsed < transitionDuration)
        {
            elapsed += Time.unscaledDeltaTime;
            if (menuCanvas != null)
                menuCanvas.alpha = initialAlpha * (1f - Mathf.SmoothStep(0f, 1f, elapsed / transitionDuration));
            yield return null;
        }
        SceneManager.LoadScene(gameplayScene);
    }

    public void QuitGame()
    {
        if (loading) return;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
