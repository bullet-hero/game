using System.Linq;
using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelRemoveColliderResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_remove_collider_resource";

        private int _colliderId;
        private CompositeCollider _cachedCollider;

        public void Init(int colliderId) => _colliderId = colliderId;
        public override void Reset()
        {
            _colliderId = IdRules.DefaultColliderId;
            _cachedCollider = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var index = level.Resources.CompositeShapes.FindIndex(c => c.ColliderId == _colliderId);
            if (index < 0) return;

            _cachedCollider = level.Resources.CompositeShapes[index];
            level.Resources.CompositeShapes.RemoveAt(index);
            levelState.Colliders.Remove(_colliderId);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedCollider == null) return;

            level.Resources.CompositeShapes.Add(_cachedCollider);
            var triangles = _cachedCollider.Triangles.Select(t => new TriangleColliderState(t));
            levelState.Colliders.Add(_cachedCollider.ColliderId, triangles, _cachedCollider.Triangles.Count);
        }
    }
}
