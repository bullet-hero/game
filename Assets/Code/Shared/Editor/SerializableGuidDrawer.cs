// v 1.2, made by vertoker (2026)

#if UNITY_EDITOR
using System;
using BH.Shared.Primitives;
using UnityEditor;
using UnityEngine;

namespace Code.Shared.Editor
{
    [CustomPropertyDrawer(typeof(SerializableGuid))]
    public class SerializableGuidDrawer : PropertyDrawer
    {
        private static readonly GUIContent kCopyContent = EditorGUIUtility.TrTextContent("Copy");
        private static readonly GUIContent kPasteContent = EditorGUIUtility.TrTextContent("Paste");
        private static readonly GUIContent kNewGuidContent = EditorGUIUtility.TrTextContent("New Guid");
        private static readonly GUIContent kEmptyGuidContent = EditorGUIUtility.TrTextContent("Empty Guid");

        public override void OnGUI(Rect position, SerializedProperty property, GUIContent label)
        {
            var serializedProperty = property.FindPropertyRelative("m_SerializedGuid");

            var e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 1 && position.Contains(e.mousePosition))
            {
                var context = new GenericMenu();

                context.AddItem(kCopyContent, false, Copy);
                context.AddItem(kPasteContent, false, Paste);
                context.AddItem(kNewGuidContent, false, NewGuid);
                context.AddItem(kEmptyGuidContent, false, EmptyGuid);

                context.ShowAsContext();
                e.Use();
            }
            
            if (serializedProperty.hasMultipleDifferentValues)
            {
                EditorGUI.showMixedValue = true;
                EditorGUI.BeginChangeCheck();
                var typed = EditorGUI.TextField(position, label, string.Empty);
                if (EditorGUI.EndChangeCheck() && Guid.TryParse(typed, out var typedGuid))
                {
                    // Explicit user edit while mixed - this one IS meant to broadcast the same
                    // value to every selected target, same as Paste/Empty Guid below.
                    serializedProperty.stringValue = typedGuid.ToString();
                }
                EditorGUI.showMixedValue = false;
                return;
            }

            var serializedGuid = serializedProperty.stringValue;
            var guid = Guid.Empty;
            if (!string.IsNullOrEmpty(serializedGuid) && !Guid.TryParse(serializedGuid, out guid))
                Debug.LogWarning($"Attempted to parse (load) invalid Guid string '{serializedGuid}'. Guid will set to Guid.Empty");

            EditorGUI.BeginChangeCheck();
            var newSerializedGuid = EditorGUI.TextField(position, label, guid.ToString());
            if (EditorGUI.EndChangeCheck())
            {
                if (!Guid.TryParse(newSerializedGuid, out guid))
                    Debug.LogWarning($"Attempted to parse (save) invalid Guid string '{newSerializedGuid}'. Guid will set to Guid.Empty");

                serializedProperty.stringValue = guid.ToString();
            }
            return;

            void Copy()
            {
                EditorGUIUtility.systemCopyBuffer = serializedProperty.stringValue;
            }
            void Paste()
            {
                serializedProperty.stringValue = EditorGUIUtility.systemCopyBuffer;
                EditorUtility.SetDirty(property.serializedObject.targetObject);

                serializedProperty.serializedObject.ApplyModifiedProperties();
            }

            void NewGuid()
            {
                var propertyPath = property.propertyPath;
                foreach (var target in property.serializedObject.targetObjects)
                {
                    var individualObject = new SerializedObject(target);
                    var individualProperty = individualObject.FindProperty(propertyPath).FindPropertyRelative("m_SerializedGuid");
                    individualProperty.stringValue = Guid.NewGuid().ToString();
                    individualObject.ApplyModifiedProperties();
                    EditorUtility.SetDirty(target);
                }
                property.serializedObject.Update();
            }
            void EmptyGuid()
            {
                serializedProperty.stringValue = Guid.Empty.ToString();
                EditorUtility.SetDirty(property.serializedObject.targetObject);

                serializedProperty.serializedObject.ApplyModifiedProperties();
            }
        }
    }
}
#endif
