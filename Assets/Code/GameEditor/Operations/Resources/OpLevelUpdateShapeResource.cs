using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelUpdateShapeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_shape_resource";

        private ShapeId _shapeId;
        private RegistryManager _registryManager;
        private string _newShapeName;
        private List<Vector2Value> _newVertices;
        private List<int> _newIndices;

        private string _cachedOldShapeName;
        private List<Vector2Value> _cachedOldVertices;
        private List<int> _cachedOldIndices;

        public void Init(ShapeId shapeId, RegistryManager registryManager, string newShapeName,
            List<Vector2Value> newVertices, List<int> newIndices)
        {
            _shapeId = shapeId;
            _registryManager = registryManager;
            _newShapeName = newShapeName;
            _newVertices = newVertices;
            _newIndices = newIndices;
        }
        public override void Reset()
        {
            _shapeId = ShapeId.Null;
            _registryManager = null;
            _newShapeName = null;
            _newVertices = null;
            _newIndices = null;
            _cachedOldShapeName = null;
            _cachedOldVertices = null;
            _cachedOldIndices = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.CompositeShapes.TryGetValue(_shapeId, out var shape)) return;

            _cachedOldShapeName = shape.ShapeName;
            _cachedOldVertices = shape.Vertices;
            _cachedOldIndices = shape.Indices;

            shape.ShapeName = _newShapeName;
            shape.Vertices = _newVertices;
            shape.Indices = _newIndices;
            Apply(shape, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldVertices == null) return;
            if (!level.Resources.CompositeShapes.TryGetValue(_shapeId, out var shape)) return;

            shape.ShapeName = _cachedOldShapeName;
            shape.Vertices = _cachedOldVertices;
            shape.Indices = _cachedOldIndices;
            Apply(shape, ref levelState);
        }

        // Both runtime consumers are rebuilt from scratch rather than patched: the mesh because
        // Entities Graphics has no "edit a registered mesh" path, the triangles because a
        // NativeListedHashMap entry changes length - the same remove+re-add OpLevelObjectSpan uses
        // on Frame2Id. Every object referencing this shape picks the change up on the next frame
        // without being touched, which is the point of shapes being a shared resource.
        private void Apply(CompositeShape shape, ref LevelState levelState)
        {
            _registryManager.UpdateUserShape(shape);
            levelState.ShapeInstances.UpdateShape(shape.ShapeId, _registryManager.ShapeMeshes);

            levelState.CompositeShapes.Remove(shape.ShapeId);
            var triangles = new List<TriangleShapeState>();
            ShapeMeshUtils.ExpandTriangles(shape.Vertices, shape.Indices, triangles);
            levelState.CompositeShapes.Add(shape.ShapeId, triangles, triangles.Count);
        }
    }
}
