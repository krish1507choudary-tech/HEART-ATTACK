#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(HeartfirePhase))]
public class HeartfirePhaseEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying) return;
        HeartfirePhase phase = (HeartfirePhase)target;
        EditorGUILayout.Space();
        EditorGUILayout.HelpBox("Move the saved route points to change automatic movement. " +
            "The player only fires; the gun aims automatically. Preview shows the saved gun and Black Hearts.", MessageType.Info);
        if (GUILayout.Button("Show Shooting Phase Preview")) Preview(phase, true);
        if (GUILayout.Button("Hide Shooting Phase Preview")) Preview(phase, false);
    }

    private static void Preview(HeartfirePhase phase, bool visible)
    {
        if (phase.arena == null) return;
        Undo.RecordObject(phase.arena, "Preview Heartfire");
        phase.arena.SetActive(visible);
        if (phase.instructions != null)
        {
            Undo.RecordObject(phase.instructions, "Preview Heartfire UI");
            phase.instructions.SetActive(visible);
        }
        if (phase.enemies != null)
            foreach (HeartfireEnemy enemy in phase.enemies)
                if (enemy != null)
                {
                    Undo.RecordObject(enemy.gameObject, "Preview Black Heart");
                    enemy.gameObject.SetActive(visible);
                }
        EditorSceneManager.MarkSceneDirty(phase.gameObject.scene);
        SceneView.RepaintAll();
    }
}
#endif
