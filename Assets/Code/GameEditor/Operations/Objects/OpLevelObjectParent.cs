using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Objects
{
    public class OpLevelObjectParent : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_parent";

        public ObjectId ObjectId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private ObjectId _newParentId;
        private ObjectId _cachedOldParentId;
        private int _cachedOldLayer;
        private bool _refused;

        public override bool WasRefused => _refused;

        // Parent and the compensated Layer are overridden atomically; wired by hand, as this is not an
        // EditObjectOperation leaf.
        private PrefabObject _modifiedPlacementParent;
        private ModificationKey _modifiedKeyParent;
        private Modification _cachedModificationParent;
        private PrefabObject _modifiedPlacementLayer;
        private ModificationKey _modifiedKeyLayer;
        private Modification _cachedModificationLayer;

        public void Init(ObjectId objectId, ObjectId newParentId)
        {
            ObjectId = objectId;
            _newParentId = newParentId;
        }
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            _newParentId = ObjectId.Null;
            _cachedOldParentId = ObjectId.Null;
            _cachedOldLayer = 0;
            _refused = false;

            _modifiedPlacementParent = null;
            _modifiedKeyParent = default;
            _cachedModificationParent = null;
            _modifiedPlacementLayer = null;
            _modifiedKeyLayer = default;
            _cachedModificationLayer = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;
            _refused = false;

            // A TEMPLATE'S ROOT has no parent inside its template and is not in Objects (Prefab.Root): the
            // lookup below would throw. Refused here as well as greyed in the inspector: a disabled button
            // says nothing to a shortcut or a drag.
            if (ObjectId == ObjectId.PrefabRoot)
            {
                BHLogger.LogError<OpLevelObjectParent>("A prefab template's root cannot be reparented - refused");
                _newParentId = ObjectId.Null;
                _refused = true;
                return;
            }

            var child = scope.Objects[ObjectId];
            _cachedOldParentId = child.ParentObjectId;
            _cachedOldLayer = child.Layer;

            // The runtime walks a parent chain into a fixed stack (LevelPlayerSettings.MaxChildInherit); past
            // it geometry is silently wrong. LevelRules.MaxObjectDepth is that ceiling minus the editor's
            // overlay level, and a reparent can breach it: refused as a no-op Redo (consistent under Undo).
            if (HierarchyMath.WouldExceedDepth(scope, ObjectId, _newParentId))
            {
                BHLogger.LogError<OpLevelObjectParent>(
                    $"Reparenting {ObjectId.value} would make a chain deeper than " +
                    $"{LevelRules.MaxObjectDepth} - refused");
                _newParentId = _cachedOldParentId;
                _refused = true;
                return;
            }

            // Layer is local to the parent (LayerMath): compensate the local Layer so the GLOBAL layer
            // survives the reparent (snapshot under the old parent, reassign, solve under the new one).
            var globalLayerBefore = LayerMath.GetGlobalLayer(child, scope);
            child.ParentObjectId = _newParentId;
            child.Layer = globalLayerBefore - LayerMath.GetGlobalLayer(_newParentId, scope);

            // An object inside a Prefab template has no LevelState entry of its own to touch - see
            // KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (syncLevelState)
            {
                levelState.Ids.Id2ParentId[ObjectId] = _newParentId;
                levelState.Instances.Layers[ObjectId] = child.Layer;
            }

            // A direct, level-scoped edit on a materialized Prefab child - see ModificationRecorder's
            // own doc comment. No-ops for a non-Prefab-child object (TryFindOwningPlacement finds
            // nothing) or while editing a template directly in Prefab Mode.
            ModificationRecorder.Record(scope, ObjectId, ModificationFields.ParentObjectId, child.ParentObjectId,
                out _modifiedPlacementParent, out _modifiedKeyParent, out _cachedModificationParent);
            ModificationRecorder.Record(scope, ObjectId, ModificationFields.Layer, child.Layer,
                out _modifiedPlacementLayer, out _modifiedKeyLayer, out _cachedModificationLayer);

            // The span is authored and a reparent does not edit it; the new parent decides what plays.
            // Resync, because that answer changed for the child and everything under it.
            if (syncLevelState) SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            var scope = TargetScope ?? level.Game;
            var syncLevelState = scope == level.Game;

            var child = scope.Objects[ObjectId];
            child.ParentObjectId = _cachedOldParentId;
            child.Layer = _cachedOldLayer;
            if (syncLevelState)
            {
                levelState.Ids.Id2ParentId[ObjectId] = _cachedOldParentId;
                levelState.Instances.Layers[ObjectId] = _cachedOldLayer;
                SpanStateResync.Resync(scope, ObjectId, ref levelState);
            }

            ModificationRecorder.Revert(_modifiedPlacementParent, _modifiedKeyParent, _cachedModificationParent);
            ModificationRecorder.Revert(_modifiedPlacementLayer, _modifiedKeyLayer, _cachedModificationLayer);
        }

    }
}
