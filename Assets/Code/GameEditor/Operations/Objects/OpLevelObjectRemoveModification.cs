using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Removes a single per-instance override (Modification) from a placement - e.g. via the
    // Inspector's "Modifications" list "x" button. Targets the PLACEMENT itself (not the overridden
    // child) so LevelEditor.ResyncIfPrefabScoped's IObjectTargetedOperation case fires afterward,
    // resyncing this placement's materialized children - the removed field then reverts to
    // whatever the template's own current value is (ApplyModifications no longer has this entry to
    // reapply).
    public class OpLevelObjectRemoveModification : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_remove_modification";

        public ObjectId PlacementId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => PlacementId;

        private ModificationKey _key;
        private Modification _cachedRemoved;

        public void Init(ObjectId placementId, ModificationKey key)
        {
            PlacementId = placementId;
            _key = key;
        }
        public override void Reset()
        {
            PlacementId = ObjectId.Null;
            _key = default;
            _cachedRemoved = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            _cachedRemoved = placement.Modifications.GetValueOrDefault(_key);
            placement.Modifications.Remove(_key);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedRemoved == null) return;
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            placement.Modifications[_key] = _cachedRemoved;
        }
    }
}
