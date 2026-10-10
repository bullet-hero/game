using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    /// <summary>
    /// Generate and Audit on the settings asset itself, the shape every generator takes. Generate has no
    /// menu item: a command would search for its target. <c>Tools/Build/Audit Build Specs</c> only reports.
    /// </summary>
    // A hand-written CustomEditor, not NaughtyAttributes' [Button]: a [CustomEditor] shadows
    // NaughtyInspector (see ThemeMatrixPresetScriptableEditor), and only this form carries the HelpBox.
    [CustomEditor(typeof(BuildProfileGeneratorScriptable))]
    public class BuildProfileGeneratorScriptableEditor : UnityEditor.Editor
    {
        private string _audit = string.Empty;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var settings = (BuildProfileGeneratorScriptable)target;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Writes two Build Profiles - Release and Debug - for every platform-channel pair a " +
                "BuildSpec asset claims, into " + BuildProfileGenerator.ProfileFolder + ". Only the " +
                "scripting defines and the Development Build flag are generated output; every other " +
                "setting on a profile is left exactly as it was, so this is safe to run again.\n\n" +
                "A platform whose Editor module is not installed is skipped and named in the report.",
                MessageType.Info);

            if (GUILayout.Button("Generate", GUILayout.Height(28f)))
            {
                BuildProfileGenerator.Generate(settings);
                _audit = BuildProfileGenerator.Audit(settings);
            }

            if (GUILayout.Button("Audit"))
                _audit = BuildProfileGenerator.Audit(settings);

            if (string.IsNullOrEmpty(_audit)) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Audit", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(_audit, EditorStyles.textArea, GUILayout.Height(220f));
        }
    }
}
