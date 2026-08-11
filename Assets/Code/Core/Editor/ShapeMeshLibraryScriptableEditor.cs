#if UNITY_EDITOR
using BH.Core.Models.Scriptables;
using UnityEditor;
using UnityEngine;

namespace BH.Core.Editor
{
    /// <summary>
    /// Adds the bake button to <see cref="ShapeMeshLibraryScriptable"/>'s inspector.
    /// </summary>
    [CustomEditor(typeof(ShapeMeshLibraryScriptable))]
    public class ShapeMeshLibraryScriptableEditor : UnityEditor.Editor
    {
        // The button hands its own target to the baker instead of letting the baker search for a
        // library. There is nothing stopping a project from holding more than one of these assets -
        // a work-in-progress copy, a branch's leftover - and an asset search would silently write
        // into whichever one FindAssets returned first, which is not necessarily the one on screen.

        public override void OnInspectorGUI()
        {
            DrawDefaultInspector();

            var library = (ShapeMeshLibraryScriptable)target;

            EditorGUILayout.Space();
            EditorGUILayout.HelpBox(
                "Bakes one render mesh per collider preset in GameResources, plus the per-cell " +
                "texture opacity the Auto shader verdict reads. Meshes are stored as sub-assets of " +
                "this file. Read the coverage report in the console afterwards: opaque texels " +
                "outside a mesh mean the shape is clipping its own art.",
                MessageType.Info);

            if (GUILayout.Button("Bake Shape Meshes", GUILayout.Height(28f)))
                ShapeMeshBaker.Bake(library);
        }
    }
}
#endif
