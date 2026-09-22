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

        // Only populated when _cachedObject is a PrefabObject placement - snapshotted BEFORE
        // PrefabMaterializer.DestroyPlacement clears the live ObjectIds map, so Undo can restore the
        // exact same materialized children/ids rather than re-materializing fresh ones (mirrors
        // CreateObjectOperation's own "same identity across undo/redo" cache).
        private Dictionary<ObjectId, ObjectId> _cachedObjectIds;
        private Dictionary<ObjectId, RectObject> _cachedChildren;

        // Only populated when _cachedObject is itself a MATERIALIZED CHILD of some placement
        // (ordinary object, deleted directly - not the placement itself, see the PrefabObject
        // branch above) - deleting it must also drop the owning placement's own
        // ObjectIds[_owningInnerId] entry, or the next PrefabMaterializer.Resync of that placement
        // (e.g. deleting the SAME inner object from within Prefab Mode afterward) finds a stale
        // mapping pointing at an outer id that's already gone, and either crashes or silently
        // no-ops depending on which cleanup path runs (see ResyncPlacement's ContainsKey guards).
        private PrefabObject _owningPlacement;
        private ObjectId _owningInnerId;

        // The heaviest operation in the editor and the reason the budget exists: deleting one
        // placement caches the placement plus every materialized child it owned, and deleting a
        // selection of them is one OpGroup over as many of these. _owningPlacement is NOT counted -
        // that one is still in the level.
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
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;

            // A TEMPLATE'S ROOT CANNOT BE DELETED, and refusing it here rather than only greying the
            // button is the same split every other refusal in this layer keeps: a disabled button
            // says nothing to a shortcut or to the command palette. It is not an entry in Objects at
            // all (see Prefab.Root), so the line below would throw - and a template without a root
            // is a template that materializes onto nothing. Refusing = a no-op Redo, which stays
            // consistent under Undo.
            if (ObjectId == ObjectId.PrefabRoot)
            {
                BHLogger.LogError<OpLevelDeleteObject>("A prefab template's root cannot be deleted - refused");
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