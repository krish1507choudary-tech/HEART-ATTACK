#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(GameOverPresentation))]
public class GameOverPresentationEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying) return;
        GameOverPresentation panel = (GameOverPresentation)target;
        EditorGUILayout.HelpBox("This result screen uses existing artwork and unscaled-time animation. " +
            "Expand Game Over Panel in the Hierarchy to edit every label, button and sparkle.", MessageType.Info);
        if (GUILayout.Button("Show Game Over Layout")) Preview(panel, true);
        if (GUILayout.Button("Hide Game Over Layout")) Preview(panel, false);
    }
    private static void Preview(GameOverPresentation panel, bool visible)
    {
        Undo.RecordObject(panel.gameObject, "Preview Game Over");
        panel.gameObject.SetActive(visible);
        EditorSceneManager.MarkSceneDirty(panel.gameObject.scene);
        SceneView.RepaintAll();
    }
}
#endif
