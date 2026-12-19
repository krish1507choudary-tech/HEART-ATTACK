#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

[CustomEditor(typeof(HeartstormPhase))]
public class HeartstormPhaseEditor : Editor
{
    public override void OnInspectorGUI()
    {
        DrawDefaultInspector();
        if (Application.isPlaying) return;
        HeartstormPhase p = (HeartstormPhase)target;
        EditorGUILayout.HelpBox("All cannons, rail warnings, beams and spears are saved scene objects using existing artwork.", MessageType.Info);
        if (GUILayout.Button("Show Heartstorm Preview")) EncounterPreview.Show(p.arena, true);
        if (GUILayout.Button("Hide Heartstorm Preview")) EncounterPreview.Show(p.arena, false);
    }
}
internal static class EncounterPreview
{
    public static void Show(GameObject arena, bool visible)
    {
        if (arena == null) return;
        Undo.RecordObject(arena, "Preview Encounter");
        arena.SetActive(visible);
        EditorSceneManager.MarkSceneDirty(arena.scene);
        SceneView.RepaintAll();
    }
}
#endif
