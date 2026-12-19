#if UNITY_EDITOR
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>Bind the existing Aseprite hover sprites before serializing a player build.</summary>
public class MainMenuBuildBindings : IProcessSceneWithReport
{
    public int callbackOrder => 0;

    public void OnProcessScene(Scene scene, BuildReport report)
    {
        foreach (GameObject root in scene.GetRootGameObjects())
            foreach (MainMenuButtonFeedback button in root.GetComponentsInChildren<MainMenuButtonFeedback>(true))
                button.ResolveExistingArt();
    }
}
#endif
