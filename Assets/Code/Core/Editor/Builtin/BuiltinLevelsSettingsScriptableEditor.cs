#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor.Builtin
{
    /// <summary>
    /// Sync and Restore, on the settings asset itself - the same arrangement as the shape generator
    /// next door, and for the same reason: both act on the asset the author is looking at rather
    /// than on one a menu item had to go and find.
    /// </summary>
    [CustomEditor(typeof(BuiltinLevelsSettingsScriptable))]
    public class BuiltinLevelsSettingsScriptableEditor : UnityEditor.Editor
    {
        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var settings = (BuiltinLevelsSettingsScriptable)target;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Sync copies each level from persistentData/levels/<Source Level Id>/ into " +
                BuiltinLevelBaker.ProjectLevelsPath + "/<Slug>/ and rewrites index.json. Restore " +
                "copies it back the other way.\n\n" +
                "The copy is byte-for-byte except one field: metadata's LevelId, which Sync sets to " +
                "Builtin Level Id and Restore sets back to Source Level Id. Player statistics attach " +
                "to the builtin id, so it must never change once a build has shipped.",
                MessageType.Info);

            using (new EditorGUI.DisabledScope(settings.Levels.Count == 0))
            {
                if (GUILayout.Button("Sync", GUILayout.Height(28f))) settings.Sync();
                if (GUILayout.Button("Restore")) settings.Restore();
            }
        }
    }
}
#endif
