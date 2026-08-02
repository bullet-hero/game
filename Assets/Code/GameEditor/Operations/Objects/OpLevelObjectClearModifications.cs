using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;

namespace BH.GameEditor.Operations.Objects
{
    // Clears every per-instance override (Modification) on a placement at once - e.g. via the
    // Inspector's "Modifications" list "Clear All" button. Same IObjectTargetedOperation/Resync
    // mechanics as OpLevelObjectRemoveModifications, just for the whole set instead of a subset.
    public class OpLevelObjectClearModifications : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_clear_modifications";

        public ObjectId PlacementId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => PlacementId;

        private Dictionary<ModificationKey, Modification> _cachedModifications;

        public void Init(ObjectId placementId)
        {
            PlacementId = placementId;
        }
        public override void Reset()
        {
            PlacementId = ObjectId.Null;
            _cachedModifications = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            _cachedModifications = placement.Modifications.CopyDictionaryManaged();
            placement.Modifications.Clear();
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_cachedModifications == null) return;
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            placement.Modifications = _cachedModifications.CopyDictionaryManaged();
        }
    }
}
