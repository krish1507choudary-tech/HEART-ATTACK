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

    private void Start()
    {
        Time.timeScale = 1f;
        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Confined;
        if (menuCanvas != null) menuCanvas.alpha = 0f;
        StartCoroutine(RevealMenu());
        if (EventSystem.current != null && playButton != null)
            EventSystem.current.SetSelectedGameObject(playButton.gameObject);
    }

    private void LateUpdate()
    {
        if (!Application.isFocused) return;
        Cursor.visible = false;
        if (Cursor.lockState != CursorLockMode.Confined)
            Cursor.lockState = CursorLockMode.Confined;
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
