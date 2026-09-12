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

        // Two independent fields overridden atomically by a reparent (Parent itself, and the
        // compensated Layer below) - see EditObjectOperation's own doc comment on
        // RecordModification/OpLevelObjectAlignment's matching two-field pattern. Wired by hand
        // since this is a direct LevelEditorOperation, not an EditObjectOperation leaf.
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

            // A TEMPLATE'S ROOT HAS NO PARENT INSIDE ITS TEMPLATE and is not an entry in Objects at
            // all (see Prefab.Root), so the lookup below would throw and the move would mean
            // nothing: the root is what the template's top level hangs off. Refused here as well as
            // greyed in the inspector, for the depth refusal's reason - a disabled button says
            // nothing to a shortcut or to a drag.
            if (ObjectId == ObjectId.PrefabRoot)
            {
                BHLogger.LogError<OpLevelObjectParent>("A prefab template's root cannot be reparented - refused");
                _newParentId = ObjectId.Null;
                return;
            }

            var child = scope.Objects[ObjectId];
            _cachedOldParentId = child.ParentObjectId;
            _cachedOldLayer = child.Layer;

            // The runtime walks a parent chain into a fixed-size stack (LevelPlayerSettings
            // .MaxChildInherit) and, past it, composes an object against a mid-chain ancestor rather
            // than its root - silently wrong geometry. LevelRules.MaxObjectDepth is that ceiling
            // minus the level the editor's own overlays occupy, and a reparent is the one edit that
            // can breach it, so it is refused here rather than left to the validator to report after
            // the fact. Refusing = a no-op Redo, which stays consistent under Undo.
            if (HierarchyMath.WouldExceedDepth(scope, ObjectId, _newParentId))
            {
                BHLogger.LogError<OpLevelObjectParent>(
                    $"Reparenting {ObjectId.value} would make a chain deeper than " +
                    $"{LevelRules.MaxObjectDepth} - refused");
                _newParentId = _cachedOldParentId;
                return;
            }

            // Layer is local to the immediate parent everywhere (see BH.Core.Utils.LayerMath) - a
            // reparent alone would otherwise silently change the child's EFFECTIVE/global layer
            // just because the new parent's own accumulated layer differs. Preserve the global
            // layer by compensating the local Layer field: snapshot the global layer under the OLD
            // parent, reassign, then solve for whatever local Layer keeps the global layer the same
            // under the NEW parent.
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

            // The child's own span is authored data and a reparent is not an edit of it, so it is
            // left exactly as it is - the new parent decides which part of it plays, and moving the
            // object back under a parent that covers it makes all of it play again. Resync is still
            // needed because that answer just changed for the child and for everything under it.
            if (syncLevelState) SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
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
