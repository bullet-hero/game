// v 1.1, made by vertoker (2024)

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
            
            Event e = Event.current;
            if (e.type == EventType.MouseDown && e.button == 1 && position.Contains(e.mousePosition)) {
          
                var context = new GenericMenu();
                
                context.AddItem(kCopyContent, false, Copy);
                context.AddItem(kPasteContent, false, Paste);
                context.AddItem(kNewGuidContent, false, NewGuid);
                context.AddItem(kEmptyGuidContent, false, EmptyGuid);
          
                context.ShowAsContext();
            }
            
            var serializedGuid = serializedProperty.stringValue;
            var guid = Guid.Empty;
            if (!string.IsNullOrEmpty(serializedGuid) && !Guid.TryParse(serializedGuid, out guid))
                Debug.LogWarning($"Attempted to parse (load) invalid Guid string '{serializedGuid}'. Guid will set to Guid.Empty");
            
            serializedGuid = guid.ToString();
            
            serializedGuid = EditorGUI.TextField(position, label, serializedGuid);
            
            if (!Guid.TryParse(serializedGuid, out guid))
                Debug.LogWarning($"Attempted to parse (save) invalid Guid string '{serializedGuid}'. Guid will set to Guid.Empty");
            
            serializedGuid = guid.ToString();
            serializedProperty.stringValue = serializedGuid;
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
                serializedProperty.stringValue = Guid.NewGuid().ToString();
                EditorUtility.SetDirty(property.serializedObject.targetObject);
                
                serializedProperty.serializedObject.ApplyModifiedProperties();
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