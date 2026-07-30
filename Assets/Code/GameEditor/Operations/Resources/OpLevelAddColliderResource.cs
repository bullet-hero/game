using System.Linq;
using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelAddColliderResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_add_collider_resource";

        private CompositeCollider _collider;

        public void Init(CompositeCollider collider) => _collider = collider;
        public override void Reset() => _collider = null;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.CompositeShapes.Add(_collider.ColliderId, _collider);

            var triangles = _collider.Triangles.Select(t => new TriangleColliderState(t));
            levelState.Colliders.Add(_collider.ColliderId, triangles, _collider.Triangles.Count);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            level.Resources.CompositeShapes.Remove(_collider.ColliderId);
            levelState.Colliders.Remove(_collider.ColliderId);
        }
    }
}
