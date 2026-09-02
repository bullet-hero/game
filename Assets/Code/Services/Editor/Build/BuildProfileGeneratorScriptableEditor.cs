using UnityEditor;
using UnityEngine;

namespace BH.Services.Editor.Build
{
    /// <summary>
    /// Generate and Audit, on the settings asset itself - the shape every generator in this project
    /// takes. There is no menu item for Generate on purpose: a command would have to find its target
    /// by searching the project, and a generator that overwrites twenty-odd assets should act on the
    /// one an author is looking at. <c>Tools/Build/Audit Build Specs</c> stays a menu item because it
    /// only reports, and reports about the active target rather than about an asset.
    /// </summary>
    // Deliberately a hand-written CustomEditor rather than NaughtyAttributes' [Button]: a
    // [CustomEditor] replaces NaughtyInspector for this type and would kill those buttons silently
    // (see ThemeMatrixPresetScriptableEditor), and only this form can carry the HelpBox and show the
    // audit text back.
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
