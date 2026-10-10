using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations
{
    public class OpLevelDeleteObject : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_delete_object";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private RectObject _cachedObject;

        // Only for a PrefabObject placement: snapshotted BEFORE DestroyPlacement clears ObjectIds, so Undo
        // restores the same children and ids.
        private Dictionary<ObjectId, ObjectId> _cachedObjectIds;
        private Dictionary<ObjectId, RectObject> _cachedChildren;

        // Only for a MATERIALIZED CHILD: deleting it must also drop the owner's ObjectIds[_owningInnerId], or
        // the next Resync finds a stale mapping to a gone id.
        private PrefabObject _owningPlacement;
        private ObjectId _owningInnerId;

        private bool _refused;

        public override bool WasRefused => _refused;

        // The heaviest operation (the reason the budget exists): a placement caches itself plus every
        // materialized child. _owningPlacement is not counted, it is still in the level.
        public override int RetainedObjects =>
            (_cachedObject == null ? 0 : 1) + (_cachedChildren?.Count ?? 0);

        // Described AFTER the object has left the scope, so OperationDetails.Object answers the
        // bare id - the cached instance is what still knows the name, which is the half worth
        // reading on a row that says "deleted".
        public override string Describe(Level level) => OperationDetails.Join(
            _cachedObject == null
                ? OperationDetails.Object(TargetScope ?? level?.Game, ObjectId)
                : "#" + ObjectId.value + (string.IsNullOrEmpty(_cachedObject.Name)
                    ? null
                    : " \"" + _cachedObject.Name + "\""),
            _cachedObject == null ? null : OperationDetails.Span(_cachedObject.Span),
            _cachedChildren == null || _cachedChildren.Count == 0
                ? null
                : "+" + _cachedChildren.Count + " children");

        public void Init(ObjectId objectId) => ObjectId = objectId;

        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _cachedObject = null;
            _cachedObjectIds = null;
            _cachedChildren = null;
            _owningPlacement = null;
            _owningInnerId = ObjectId.Null;
            _refused = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            _refused = false;

            // A TEMPLATE'S ROOT CANNOT BE DELETED: it is not in Objects (Prefab.Root) so the line below would
            // throw, and a rootless template materializes onto nothing. Refused here too (a disabled button
            // says nothing to a shortcut); a no-op Redo is Undo-safe.
            if (ObjectId == ObjectId.PrefabRoot)
            {
                BHLogger.LogError<OpLevelDeleteObject>("A prefab template's root cannot be deleted - refused");
                _refused = true;
                return;
            }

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
            else
            {
                _owningPlacement = null;
                _owningInnerId = ObjectId.Null;
                if (BH.Core.Services.PrefabMaterializer.TryFindOwningPlacement(scope, ObjectId, out var owner))
                {
                    foreach (var pair in owner.ObjectIds)
                    {
                        if (pair.Value != ObjectId) continue;
                        _owningPlacement = owner;
                        _owningInnerId = pair.Key;
                        owner.ObjectIds.Remove(pair.Key);
                        break;
                    }
                }
            }

            if (syncLevelState) StateBuilder.RemoveObject(ObjectId, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            var framerate = level.Settings.Fps;

            scope.Objects.Add(_cachedObject.ObjectId, _cachedObject);

            if (_cachedObject is PrefabObject placement && _cachedObjectIds != null)
            {
                foreach (var child in _cachedChildren.Values)
                {
                    scope.Objects.Add(child.ObjectId, child);
                    if (syncLevelState) StateBuilder.AddObject(child, scope, ref levelState, framerate);
                }

                foreach (var pair in _cachedObjectIds)
                    placement.ObjectIds[pair.Key] = pair.Value;
            }
            else if (_owningPlacement != null)
            {
                _owningPlacement.ObjectIds[_owningInnerId] = ObjectId;
            }

            if (syncLevelState) StateBuilder.AddObject(_cachedObject, scope, ref levelState, framerate);
        }
    }
}