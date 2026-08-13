using System;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // Baked output, never hand-edited: ShapeMeshBaker regenerates the whole asset from
    // GameResources.CompositeShapes, index-aligned with that array. The alignment used to be stated
    // against the atlas cell index instead - the same number by construction - but the atlas is gone
    // and the preset array is the only ordering left.
    //
    // The meshes live as SUB-ASSETS of this one file rather than as 80 loose .mesh files, so a
    // re-bake is one atomic write and adding a shape does not add two more files to review.

    /// <summary> Per-shape render meshes baked from the shape presets. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ShapeMeshLibraryScriptable),
        fileName = nameof(ShapeMeshLibraryScriptable))]
    public class ShapeMeshLibraryScriptable : ScriptableObject
    {
        [SerializeField] private Mesh[] _meshes = Array.Empty<Mesh>();

        // One conservative bounds for every shape. RenderMeshUtility.AddComponents writes RenderBounds
        // once from the PROTOTYPE's mesh and nothing recomputes it when MaterialMeshInfo.Mesh changes
        // per entity, so the prototype gets this instead - too-small bounds make objects vanish near
        // the frustum edge, which reads as a culling bug and is miserable to trace.
        [SerializeField] private Bounds _unionBounds = new(Vector3.zero, Vector3.one);

        public int Count => _meshes.Length;
        public Bounds UnionBounds => _unionBounds;

        public Mesh GetMesh(int shapeIndex) =>
            shapeIndex >= 0 && shapeIndex < _meshes.Length ? _meshes[shapeIndex] : null;

#if UNITY_EDITOR
        /// <summary> Bake-time write path. Editor only - nothing at runtime may reshape this. </summary>
        public void SetBaked(Mesh[] meshes, Bounds unionBounds)
        {
            _meshes = meshes;
            _unionBounds = unionBounds;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
