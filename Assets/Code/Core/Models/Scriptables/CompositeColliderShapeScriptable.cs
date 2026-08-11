using System.Collections.Generic;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared;
using BH.Shared.Primitives;
using NaughtyAttributes;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.Serialization;

namespace BH.Core.Models.Scriptables
{
    // Geometry is stored INDEXED (vertices + indices) rather than as the flat triangle soup it used
    // to be, because the same data now feeds two consumers that want opposite layouts: a render mesh
    // wants shared vertices, and the collision jobs want contiguous triples. Indexed is the form that
    // can be converted to the other without guessing - going the other way means welding by epsilon,
    // and PhysicsComposer's adjacent polygons do not agree bit for bit on a shared edge.
    //
    // Triangles stays the public face and is materialized on first read, so LevelStateBuilder,
    // ColliderPreviewUtils and everything else see exactly the data they always saw. Coordinates are
    // the AUTHORED ones, VisualPivot not applied - see ShapeMeshUtils for why that offset belongs to
    // the mesh alone.

    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(CompositeColliderShapeScriptable),
        fileName = nameof(CompositeColliderShapeScriptable))]
    public class CompositeColliderShapeScriptable : ScriptableObject, ICompositeColliderShape
    {
        [SerializeField] private SerializableGuid _guid = new();
        public ColliderId ColliderId => new(_guid);

#if UNITY_EDITOR
        // Editor-only authoring convenience - matches the game-defined ColliderId.Xxx constants
        // (BH.SDK.Models.Primitives.ColliderId), which are all GuidHelper.FromIntAtEnd(N) for a
        // fixed N (1=Square, 2=Circle, 3=Triangle, ... same numbering as TextureResourceId). Type
        // the matching N here and press the button instead of hand-computing/pasting a Guid.
        [SerializeField] private int _colliderIndex;

        [Button("Set Guid From Index")]
        private void SetGuidFromIndex()
        {
            _guid = GuidHelper.FromIntAtEnd(_colliderIndex);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        [field: FormerlySerializedAs("Pivot")]
        [field: SerializeField] public float2 VisualPivot { get; private set; } = defaults.pivot;

        [SerializeField] private List<float2> _vertices = new();
        [SerializeField] private List<int> _indices = new();

        public IReadOnlyList<float2> Vertices => _vertices;
        public IReadOnlyList<int> Indices => _indices;

        private List<TriangleColliderState> _trianglesCache;

        /// <summary> The shape as flat triangles, in authored coordinates. Materialized once and
        /// cached - the asset itself stores the indexed form. </summary>
        public IReadOnlyList<TriangleColliderState> Triangles
        {
            get
            {
                if (_trianglesCache != null) return _trianglesCache;

                _trianglesCache = new List<TriangleColliderState>(_indices.Count / 3);
                ShapeMeshUtils.ExpandTriangles(_vertices, _indices, _trianglesCache);
                return _trianglesCache;
            }
        }

        /// <summary> Replaces the geometry, welding the given soup. Editor authoring only. </summary>
        public void SetTriangles(IReadOnlyList<TriangleColliderState> triangles)
        {
            ShapeMeshUtils.BuildIndexed(triangles, _vertices, _indices);
            _trianglesCache = null;
        }

        private void OnValidate() => _trianglesCache = null;
    }
}
