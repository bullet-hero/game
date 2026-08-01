using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class OpLevelDeleteObject : LevelEditorOperation
    {
        public override string OperationNameKey => "op_level_delete_object";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;

        private RectObject _cachedObject;

        // Only populated when _cachedObject is a PrefabObject placement - snapshotted BEFORE
        // PrefabMaterializer.DestroyPlacement clears the live ObjectIds map, so Undo can restore the
        // exact same materialized children/ids rather than re-materializing fresh ones (mirrors
        // CreateObjectOperation's own "same identity across undo/redo" cache).
        private Dictionary<ObjectId, ObjectId> _cachedObjectIds;
        private Dictionary<ObjectId, RectObject> _cachedChildren;

        public void Init(ObjectId objectId) => ObjectId = objectId;
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _cachedObject = null;
            _cachedObjectIds = null;
            _cachedChildren = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;

            _cachedObject = scope.Objects[ObjectId];
            scope.Objects.Remove(ObjectId);

            if (_cachedObject is PrefabObject placement)
            {
                _cachedObjectIds = new Dictionary<ObjectId, ObjectId>(placement.ObjectIds);
                _cachedChildren = new Dictionary<ObjectId, RectObject>(placement.ObjectIds.Count);
                foreach (var outerId in placement.ObjectIds.Values)
                    _cachedChildren[outerId] = scope.Objects[outerId];

                PrefabMaterializer.DestroyPlacement(placement, scope, syncLevelState, ref levelState);
            }

            if (syncLevelState) StateBuilder.RemoveObject(ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var framerate = level.Settings.Framerate;

            scope.Objects.Add(_cachedObject.ObjectId, _cachedObject);

            if (_cachedObject is PrefabObject placement && _cachedObjectIds != null)
            {
                foreach (var child in _cachedChildren.Values)
                {
                    scope.Objects.Add(child.ObjectId, child);
                    if (syncLevelState) StateBuilder.AddObject(child, ref levelState, framerate);
                }
                foreach (var pair in _cachedObjectIds)
                    placement.ObjectIds[pair.Key] = pair.Value;
            }

            if (syncLevelState) StateBuilder.AddObject(_cachedObject, ref levelState, framerate);
        }
    }
}
