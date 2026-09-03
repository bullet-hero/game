using System;
using System.Collections.Generic;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.Shared.Primitives;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Models.Scriptables
{
    // ONE ASSET, NOT A LIST OF THEM PLUS A SECOND ASSET BESIDE IT. The library this replaces was 78
    // separate CompositeShapeScriptables referenced by an array on GameResources, with the render
    // meshes in a DIFFERENT asset that had to stay index-aligned with that array - an invariant held
    // together by a comment. The catalogue is 497 entries now, so both halves of that arrangement
    // stopped being tenable at once: 497 files to review, and 497 chances for the two arrays to
    // drift.
    //
    // The mesh therefore lives INSIDE the entry that owns the geometry it was built from. There is
    // no index to keep aligned, because there is no second array. Entries are sorted by id, so
    // adding a form appends to the middle without touching what is already there and without
    // renaming a single file.
    //
    // COORDINATES ARE AUTHORED, EVERYWHERE. Vertices, Indices and Triangles all describe the same
    // points the generator produced, and the render mesh is built from those same numbers - so a
    // shape's hitbox and its pixels agree because they are literally the same data, not because two
    // code paths remember to apply the same transform.

    /// <summary> One built-in shape: its geometry, its baked render mesh, and the id both answer to. </summary>
    [Serializable]
    public class ShapePresetEntry : ICompositeShape
    {
        [SerializeField] private SerializableGuid _guid = new();
        [SerializeField] private string _name = string.Empty;
        [SerializeField] private List<float2> _vertices = new();
        [SerializeField] private List<int> _indices = new();

        // A sub-asset of the library file, written by the generator. Held here rather than in a
        // parallel array so that "which mesh belongs to which shape" cannot be got wrong.
        [SerializeField] private Mesh _mesh;

        public ShapeId ShapeId => new(_guid);

        /// <summary> The catalogue name - Hexagon_S4_2_T8_I. Decodable, and the only label the
        /// editor's pickers and search have to show. </summary>
        public string Name => _name;

        public IReadOnlyList<float2> Vertices => _vertices;
        public IReadOnlyList<int> Indices => _indices;
        public Mesh Mesh => _mesh;

        private List<TriangleShapeState> _trianglesCache;

        // THE CACHE IS CHECKED AGAINST THE DATA IT CAME FROM, not merely against being null, and
        // that is the difference between a cache and a wrong answer that never expires. This class
        // is filled by UNITY: the object exists first, holding the empty lists its field
        // initializers gave it, and _vertices/_indices arrive afterwards. One read landing in that
        // window materialized zero triangles - and a null check calls zero triangles "already
        // built", so every later read got them too, for the life of the loaded asset.
        //
        // Nothing failed where it happened. The shape still drew (rendering takes Mesh, a different
        // half of the entry) and only its HITBOX was gone, since LevelStateBuilder builds a
        // preset's collider out of exactly this - which is the silent-failure shape the fixture in
        // Core/Tests exists to catch, and did.
        //
        // Comparing the COUNT is what makes an empty cache distinguishable from an unbuilt one. An
        // "invalidate on write" hook cannot: the write nobody here controls is Unity's own, and
        // SetGenerated - the one write this class does control - already clears it.

        /// <summary> The shape as flat triangles, in authored coordinates - the same ones the render
        /// mesh is built from. Materialized once and kept while it still matches the indices. </summary>
        public IReadOnlyList<TriangleShapeState> Triangles
        {
            get
            {
                var expected = (_indices?.Count ?? 0) / 3;
                if (_trianglesCache != null && _trianglesCache.Count == expected)
                    return _trianglesCache;

                _trianglesCache ??= new List<TriangleShapeState>(expected);
                ShapeMeshUtils.ExpandTriangles(_vertices, _indices, _trianglesCache);
                return _trianglesCache;
            }
        }

#if UNITY_EDITOR
        /// <summary> Generator write path. Editor only - nothing at runtime may reshape a preset. </summary>
        public void SetGenerated(ShapeId shapeId, string name,
            List<float2> vertices, List<int> indices, Mesh mesh)
        {
            _guid = new SerializableGuid(shapeId.value);
            _name = name;
            _vertices = vertices;
            _indices = indices;
            _mesh = mesh;
            _trianglesCache = null;
        }
#endif
    }

    /// <summary> Every built-in shape the game ships, generated rather than authored. </summary>
    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(ShapePresetLibraryScriptable),
        fileName = nameof(ShapePresetLibraryScriptable))]
    public class ShapePresetLibraryScriptable : ScriptableObject
    {
        [SerializeField] private List<ShapePresetEntry> _entries = new();

        // One conservative bounds for every shape. RenderMeshUtility.AddComponents writes RenderBounds
        // once from the PROTOTYPE's mesh and nothing recomputes it when MaterialMeshInfo.Mesh changes
        // per entity, so the prototype gets this instead - too-small bounds make objects vanish near
        // the frustum edge, which reads as a culling bug and is miserable to trace.
        [SerializeField] private Bounds _unionBounds = new(Vector3.zero, Vector3.one);

        public IReadOnlyList<ShapePresetEntry> Entries => _entries;
        public int Count => _entries.Count;
        public Bounds UnionBounds => _unionBounds;

        // Built once and kept, because the callers are the ones that hurt: the inspector's shape
        // label and the editor's search provider both used to LINEAR-SCAN the preset array, which
        // was survivable at 78 entries and is not at 497.
        private Dictionary<ShapeId, ShapePresetEntry> _byId;

        public bool TryGet(ShapeId shapeId, out ShapePresetEntry entry)
        {
            if (_byId == null) BuildIndex();
            return _byId.TryGetValue(shapeId, out entry);
        }

        private void BuildIndex()
        {
            _byId = new Dictionary<ShapeId, ShapePresetEntry>(_entries.Count);
            foreach (var entry in _entries)
            {
                if (entry == null) continue;
                _byId[entry.ShapeId] = entry;
            }
        }

        private void OnEnable() => _byId = null;
        private void OnValidate() => _byId = null;

#if UNITY_EDITOR
        /// <summary> Generator write path. Editor only - this asset is output, never authored. </summary>
        public void SetGenerated(List<ShapePresetEntry> entries, Bounds unionBounds)
        {
            _entries = entries;
            _unionBounds = unionBounds;
            _byId = null;
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif
    }
}
