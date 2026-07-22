#if UNITY_EDITOR
using BH.Core.Models.Scriptables;
using BH.SDK.Rules;
using NaughtyAttributes.Editor;
using UnityEditor;
using UnityEngine;

namespace Services.UnityEditor
{
    /// <summary>
    /// Custom Editor for ThemeMatrixPresetScriptable - draws the raw float4[] Matrix backing field
    /// (Unity.Mathematics structs have no built-in color drawer, only a plain x/y/z/w foldout) as an
    /// 8x8 grid of ColorField swatches instead, since every entry is always meant to be authored as
    /// an RGBA color (mirrors the in-game ThemeEditorView's own editing grid for the SDK-side
    /// Theme.Matrix/Color4Value[] counterpart). Only the Inspector presentation changes - the
    /// backing storage stays float4[] for GamePlayer/Burst.
    ///
    /// Inherits NaughtyInspector (the package's own default Object editor) instead of plain
    /// UnityEditor.Editor so ThemeMatrixPresetScriptable's [Button] ResetColors still renders -
    /// registering a [CustomEditor] for this exact type would otherwise shadow NaughtyInspector's
    /// generic typeof(UnityEngine.Object) match and silently drop button/Naughty-attribute support.
    /// </summary>
    [CustomEditor(typeof(ThemeMatrixPresetScriptable))]
    public class ThemeMatrixPresetScriptableEditor : NaughtyInspector
    {
        // ValueRules.ThemeCount is always a perfect square (8x8) - derived instead of a hardcoded
        // 8 so this keeps matching if ThemeCount itself ever changes.
        private static readonly int GridSide = Mathf.RoundToInt(Mathf.Sqrt(ValueRules.ThemeCount));

        private SerializedProperty _matrix;

        protected override void OnEnable()
        {
            base.OnEnable();
            _matrix = serializedObject.FindProperty("<" + nameof(ThemeMatrixPresetScriptable.Matrix) + ">k__BackingField");
        }

        public override void OnInspectorGUI()
        {
            serializedObject.Update();

            // Draw every serialized property except the script reference and Matrix (drawn below
            // as a color grid) - keeps this generic over any field ThemeMatrixPresetScriptable
            // gains later (currently just ThemeId) instead of hand-listing them.
            var iterator = serializedObject.GetIterator();
            var enterChildren = true;
            while (iterator.NextVisible(enterChildren))
            {
                enterChildren = false;
                if (iterator.propertyPath == "m_Script") continue;
                if (iterator.propertyPath == _matrix.propertyPath) continue;

                EditorGUILayout.PropertyField(iterator, true);
            }

            EditorGUILayout.Space();
            DrawMatrix();

            serializedObject.ApplyModifiedProperties();

            DrawNonSerializedFields();
            DrawNativeProperties();
            DrawButtons();
        }

        private void DrawMatrix()
        {
            var length = _matrix.arraySize;
            EditorGUILayout.LabelField($"Matrix ({length})", EditorStyles.boldLabel);

            if (length != ValueRules.ThemeCount)
            {
                EditorGUILayout.HelpBox(
                    $"Matrix has {length} entries, expected {ValueRules.ThemeCount} - use Reset Colors below to fix.",
                    MessageType.Warning);
            }

            for (var row = 0; row * GridSide < length; row++)
            {
                EditorGUILayout.BeginHorizontal();
                for (var col = 0; col < GridSide; col++)
                {
                    var index = row * GridSide + col;
                    if (index >= length) break;
                    DrawColorElement(_matrix.GetArrayElementAtIndex(index), index);
                }
                EditorGUILayout.EndHorizontal();
            }
        }

        private static void DrawColorElement(SerializedProperty element, int index)
        {
            var x = element.FindPropertyRelative("x");
            var y = element.FindPropertyRelative("y");
            var z = element.FindPropertyRelative("z");
            var w = element.FindPropertyRelative("w");

            EditorGUILayout.BeginVertical(GUILayout.Width(48));

            var color = new Color(x.floatValue, y.floatValue, z.floatValue, w.floatValue);
            EditorGUI.BeginChangeCheck();
            var newColor = EditorGUILayout.ColorField(GUIContent.none, color, true, true, false, GUILayout.Width(48));
            if (EditorGUI.EndChangeCheck())
            {
                x.floatValue = newColor.r;
                y.floatValue = newColor.g;
                z.floatValue = newColor.b;
                w.floatValue = newColor.a;
            }

            EditorGUILayout.LabelField(index.ToString(), EditorStyles.centeredGreyMiniLabel, GUILayout.Width(48));
            EditorGUILayout.EndVertical();
        }
    }
}
#endif
