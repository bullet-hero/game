#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor.Shapes
{
    /// <summary>
    /// Generate and Audit, on the settings asset itself. There is deliberately no editor window and
    /// no menu item: both would have to find their target by searching the project, and a generator
    /// that writes into a git submodule must act on the asset an author is looking at.
    /// </summary>
    [CustomEditor(typeof(ShapeGeneratorSettingsScriptable))]
    public class ShapeGeneratorSettingsScriptableEditor : UnityEditor.Editor
    {
        private string _audit = string.Empty;

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var settings = (ShapeGeneratorSettingsScriptable)target;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Rebuilds every built-in shape and its render mesh into the library asset, then " +
                "writes the ShapeId constants. Both are generated output - editing either by hand " +
                "is overwritten on the next run.", MessageType.Info);

            using (new EditorGUI.DisabledScope(settings.Library == null))
            {
                if (GUILayout.Button("Generate", GUILayout.Height(28f)))
                {
                    ShapePresetGenerator.Generate(settings);
                    _audit = ShapePresetGenerator.Audit(settings.Library);
                }

                if (GUILayout.Button("Audit"))
                    _audit = ShapePresetGenerator.Audit(settings.Library);
            }

            if (string.IsNullOrEmpty(_audit)) return;

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Audit", EditorStyles.boldLabel);
            EditorGUILayout.SelectableLabel(_audit,
                EditorStyles.textArea, GUILayout.Height(120f));
        }
    }
}
#endif
