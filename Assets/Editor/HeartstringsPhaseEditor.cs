#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(HeartstringsPhase))]
public class HeartstringsPhaseEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying) return;
        HeartstringsPhase phase = (HeartstringsPhase)target;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("All lanes, signals and projectiles are saved scene objects. " +
            "Show the preview to move or resize them by hand. Lane array order is bottom to top.", MessageType.Info);
        if (GUILayout.Button("Show Arena Preview")) Preview(phase, true);
        if (GUILayout.Button("Hide Arena Preview")) Preview(phase, false);
    }

    private static void Preview(HeartstringsPhase phase, bool visible)
    {
        if (phase.arena == null) return;
        Undo.RecordObject(phase.arena, "Toggle Heartstrings Preview");
        phase.arena.SetActive(visible);
        if (phase.instructions != null)
        {
            Undo.RecordObject(phase.instructions, "Toggle Heartstrings Instructions");
            phase.instructions.SetActive(visible);
        }
        EditorSceneManager.MarkSceneDirty(phase.gameObject.scene);
        SceneView.RepaintAll();
    }
}
#endif
