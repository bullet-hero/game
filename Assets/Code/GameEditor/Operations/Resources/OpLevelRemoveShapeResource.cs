using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveShapeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_shape_resource";

        private ShapeId _shapeId;
        private RegistryManager _registryManager;
        private CompositeShape _cachedShape;

        public void Init(ShapeId shapeId, RegistryManager registryManager)
        {
            _shapeId = shapeId;
            _registryManager = registryManager;
        }
        public override void Reset()
        {
            _shapeId = ShapeId.Null;
            _registryManager = null;
            _cachedShape = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Resources.CompositeShapes.TryGetValue(_shapeId, out _cachedShape)) return;

            level.Resources.CompositeShapes.Remove(_shapeId);

            // Objects still referencing this id keep their reference - it simply resolves to
            // nothing, so they stop drawing and stop colliding. Rewriting them here would be an
            // edit the author never asked for, and Undo could not tell it apart from their own.
            _registryManager.RemoveUserShape(_shapeId);
            levelState.ShapeInstances.RemoveShape(_shapeId);
            levelState.CompositeShapes.Remove(_shapeId);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedShape == null) return;

            level.Resources.CompositeShapes.Add(_cachedShape.ShapeId, _cachedShape);

            _registryManager.AddUserShape(_cachedShape);
            levelState.ShapeInstances.AddShape(_cachedShape.ShapeId, _registryManager.ShapeMeshes);

            var triangles = new List<TriangleShapeState>();
            ShapeMeshUtils.ExpandTriangles(_cachedShape.Vertices, _cachedShape.Indices, triangles);
            levelState.CompositeShapes.Add(_cachedShape.ShapeId, triangles, triangles.Count);
        }
    }
}
