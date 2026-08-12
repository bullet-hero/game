using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.States;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;

namespace BH.GameEditor.Operations.Resources
{
    // A shape resource now feeds BOTH runtime paths, so this operation has three things to keep in
    // lockstep rather than one: the persisted list, the collision triangles in LevelState, and the
    // render mesh registered with Entities Graphics. It used to touch only the middle one, back when
    // a user shape could be collided with but never drawn.
    //
    // Unlike the texture family, nothing here is async - a shape has no file behind it - so this
    // operation does the registration itself instead of inheriting work already done by a service.

    public class OpLevelAddShapeResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_shape_resource";

        private CompositeShape _shape;
        private RegistryManager _registryManager;

        public void Init(CompositeShape shape, RegistryManager registryManager)
        {
            _shape = shape;
            _registryManager = registryManager;
        }
        public override void Reset()
        {
            _shape = null;
            _registryManager = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.CompositeShapes.Add(_shape.ShapeId, _shape);

            _registryManager.AddUserShape(_shape);
            levelState.ShapeInstances.AddShape(_shape.ShapeId, _registryManager.ShapeMeshes);

            var triangles = new List<TriangleShapeState>();
            ShapeMeshUtils.ExpandTriangles(_shape.Vertices, _shape.Indices, triangles);
            levelState.CompositeShapes.Add(_shape.ShapeId, triangles, triangles.Count);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.CompositeShapes.Remove(_shape.ShapeId);

            _registryManager.RemoveUserShape(_shape.ShapeId);
            levelState.ShapeInstances.RemoveShape(_shape.ShapeId);
            levelState.CompositeShapes.Remove(_shape.ShapeId);
        }
    }
}
