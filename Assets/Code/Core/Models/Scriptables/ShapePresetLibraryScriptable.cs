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
    // One asset, the mesh INSIDE the entry that owns its geometry: no second array to keep index-aligned.
    // Entries are sorted by id, so adding a form touches nothing else. Coordinates are AUTHORED everywhere:
    // hitbox and pixels agree because they are the same data.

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

        // The cache is checked against its source COUNT, not null: Unity fills this object after
        // construction, and a read in that window cached zero triangles for the asset's life (hitbox gone,
        // rendering fine). An "invalidate on write" hook cannot see Unity's own write.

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

        // One conservative bounds for every shape: RenderBounds is written once from the PROTOTYPE's mesh.
        // Bounds too small make objects vanish near the frustum edge, which reads as a culling bug.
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
