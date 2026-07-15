using System.Collections.Generic;
using System.Linq;
using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Resources
{
    public class OpLevelUpdateColliderResource : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_update_collider_resource";

        private ColliderId _colliderId;
        private string _newColliderName;
        private List<TriangleCollider> _newTriangles;
        private string _cachedOldColliderName;
        private List<TriangleCollider> _cachedOldTriangles;

        public void Init(ColliderId colliderId, string newColliderName, List<TriangleCollider> newTriangles)
        {
            _colliderId = colliderId;
            _newColliderName = newColliderName;
            _newTriangles = newTriangles;
        }
        public override void Reset()
        {
            _colliderId = ColliderId.Null;
            _newColliderName = null;
            _newTriangles = null;
            _cachedOldColliderName = null;
            _cachedOldTriangles = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var collider = level.Resources.CompositeShapes.Find(collider => collider.ColliderId == _colliderId);
            if (collider == null) return;

            _cachedOldColliderName = collider.ColliderName;
            _cachedOldTriangles = collider.Triangles;
            collider.ColliderName = _newColliderName;
            collider.Triangles = _newTriangles;
            SetState(ref levelState, _colliderId, _newTriangles);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedOldTriangles == null) return;

            var collider = level.Resources.CompositeShapes.Find(c => c.ColliderId == _colliderId);
            if (collider == null) return;

            collider.ColliderName = _cachedOldColliderName;
            collider.Triangles = _cachedOldTriangles;
            SetState(ref levelState, _colliderId, _cachedOldTriangles);
        }

        // Frame2Id-style remove+re-add — same technique OpLevelObjectStartFrame/EndFrame use for
        // updating a single-key entry in a NativeListedHashMap in place.
        private static void SetState(ref LevelState levelState, ColliderId colliderId, List<TriangleCollider> triangles)
        {
            levelState.Colliders.Remove(colliderId);
            var states = triangles.Select(triangle => new TriangleColliderState(triangle));
            levelState.Colliders.Add(colliderId, states, triangles.Count);
        }
    }
}
