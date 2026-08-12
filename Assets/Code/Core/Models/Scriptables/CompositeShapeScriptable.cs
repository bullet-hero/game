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

namespace BH.Core.Models.Scriptables
{
    // Geometry is stored INDEXED (vertices + indices) rather than as the flat triangle soup it used
    // to be, because the same data feeds two consumers that want opposite layouts: a render mesh
    // wants shared vertices, and the collision jobs want contiguous triples. Indexed is the form that
    // can be converted to the other without guessing - going the other way means welding by epsilon,
    // and PhysicsComposer's adjacent polygons do not agree bit for bit on a shared edge.
    //
    // COORDINATES ARE AUTHORED, EVERYWHERE. Vertices, Indices and Triangles all describe the same
    // points the preset was drawn with, and the render mesh is built from those same numbers - so a
    // shape's hitbox and its pixels agree because they are literally the same data, not because two
    // code paths remember to apply the same transform.
    //
    // A preset reaching outside [-0.5, 0.5] is intentional (31 of the 80 do, up to 0.577) and is NOT
    // corrected here. Where a shape sits inside its object is the object's pivot against the quad
    // bounds; re-centring the geometry on its own bounding box was tried and moved every one of those
    // presets off the reference points they were authored against - visible immediately in the
    // TestCollision scene.

    [CreateAssetMenu(menuName = "Game/Presets/" + nameof(CompositeShapeScriptable),
        fileName = nameof(CompositeShapeScriptable))]
    public class CompositeShapeScriptable : ScriptableObject, ICompositeShape
    {
        [SerializeField] private SerializableGuid _guid = new();
        public ShapeId ShapeId => new(_guid);

#if UNITY_EDITOR
        // Editor-only authoring convenience - matches the game-defined ShapeId.Xxx constants
        // (BH.SDK.Models.Primitives.ShapeId), which are all GuidHelper.FromIntAtEnd(N) for a fixed N
        // (1=Square, 2=Circle, 3=Triangle, ... same numbering as TextureResourceId). Type the
        // matching N here and press the button instead of hand-computing/pasting a Guid.
        [SerializeField] private int _shapeIndex;

        [Button("Set Guid From Index")]
        private void SetGuidFromIndex()
        {
            _guid = GuidHelper.FromIntAtEnd(_shapeIndex);
            UnityEditor.EditorUtility.SetDirty(this);
        }
#endif

        // Authoring hint only: nothing in the render or collision path reads it. It records the pivot
        // the author should give an object using this shape - a different question from where the
        // geometry itself sits, which is answered by the coordinates above and nothing else.
        [SerializeField] private float2 _visualPivot = defaults.pivot;
        public float2 VisualPivot => _visualPivot;

        [SerializeField] private List<float2> _vertices = new();
        [SerializeField] private List<int> _indices = new();

        /// <summary> Authored corners. The baker and the authoring window read these; collision
        /// wants the expanded <see cref="Triangles"/> form of the same numbers. </summary>
        public IReadOnlyList<float2> Vertices => _vertices;
        public IReadOnlyList<int> Indices => _indices;

        private List<TriangleShapeState> _trianglesCache;

        /// <summary> The shape as flat triangles, in authored coordinates - the same ones the render
        /// mesh is built from. Materialized once and cached. </summary>
        public IReadOnlyList<TriangleShapeState> Triangles
        {
            get
            {
                if (_trianglesCache != null) return _trianglesCache;

                _trianglesCache = new List<TriangleShapeState>(_indices.Count / 3);
                ShapeMeshUtils.ExpandTriangles(_vertices, _indices, _trianglesCache);
                return _trianglesCache;
            }
        }

        /// <summary> Replaces the geometry, welding the given soup. Editor authoring only. </summary>
        public void SetTriangles(IReadOnlyList<TriangleShapeState> triangles)
        {
            ShapeMeshUtils.BuildIndexed(triangles, _vertices, _indices);
            _trianglesCache = null;
        }

        private void OnValidate() => _trianglesCache = null;
    }
}
