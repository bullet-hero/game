using System;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // Baked output, never hand-edited: ShapeMeshBaker regenerates the whole asset from
    // GameResources.CompositeShapes plus the atlas. Everything here is index-aligned with the atlas
    // cell index (TextureResourceId minus MinGameDefinedValue), which is the same single integer
    // that already ties an atlas cell, a collider preset asset and a ColliderId together.
    //
    // The meshes live as SUB-ASSETS of this one file rather than as 80 loose .mesh files, so a
    // re-bake is one atomic write and adding a shape does not add two more files to review.

    /// <summary>
    /// Per-shape render meshes baked from the collider presets, plus the per-cell texture opacity
    /// the Auto shader verdict needs.
    /// </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ShapeMeshLibraryScriptable),
        fileName = nameof(ShapeMeshLibraryScriptable))]
    public class ShapeMeshLibraryScriptable : ScriptableObject
    {
        [SerializeField] private Mesh[] _meshes = Array.Empty<Mesh>();

        // Whether a cell's art is fully opaque everywhere the mesh covers. Computed at bake because
        // it needs the atlas readable, which it only is in the Editor - and because scanning 80 cells
        // of a 2048 texture at every level load would be paid for nothing that ever changes.
        [SerializeField] private bool[] _textureOpaque = Array.Empty<bool>();

        // One conservative bounds for every shape. RenderMeshUtility.AddComponents writes RenderBounds
        // once from the PROTOTYPE's mesh and nothing recomputes it when MaterialMeshInfo.Mesh changes
        // per entity, so the prototype gets this instead - too-small bounds make objects vanish near
        // the frustum edge, which reads as a culling bug and is miserable to trace.
        [SerializeField] private Bounds _unionBounds = new(Vector3.zero, Vector3.one);

        public int Count => _meshes.Length;
        public Bounds UnionBounds => _unionBounds;

        public Mesh GetMesh(int shapeIndex) =>
            shapeIndex >= 0 && shapeIndex < _meshes.Length ? _meshes[shapeIndex] : null;

        /// <summary> Is this cell's art fully opaque? False for anything unknown, which keeps an
        /// unbaked or out-of-range index on the safe (transparent) side. </summary>
        public bool IsTextureOpaque(int shapeIndex) =>
            shapeIndex >= 0 && shapeIndex < _textureOpaque.Length && _textureOpaque[shapeIndex];

#if UNITY_EDITOR
        /// <summary> Bake-time write path. Editor only - nothing at runtime may reshape this. </summary>
        public void SetBaked(Mesh[] meshes, bool[] textureOpaque, Bounds unionBounds)
        {
            _meshes = meshes;
            _textureOpaque = textureOpaque;
            _unionBounds = unionBounds;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
