using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Removes one or more per-instance overrides (Modification) from a placement in a single undo
    // step - e.g. via the Inspector's "Modifications" list "x" button (one key) or a per-field
    // OverrideToggle bound to several paths at once (e.g. Text Alignment's Horizontal+Vertical -
    // one checkbox, two Modification entries, revert both together). Targets the PLACEMENT itself
    // (not the overridden child) so LevelEditor.ResyncIfPrefabScoped's IObjectTargetedOperation case
    // fires afterward, resyncing this placement's materialized children - the removed field(s) then
    // revert to whatever the template's own current value is (ApplyModifications no longer has these
    // entries to reapply).
    public class OpLevelObjectRemoveModifications : LevelEditorOperation, IObjectTargetedOperation
    {
        public override string OperationNameKey => "op_level_object_remove_modifications";

        public ObjectId PlacementId { get; private set; } = ObjectId.Null;
        ObjectId IObjectTargetedOperation.TargetObjectId => PlacementId;

        private readonly List<ModificationKey> _keys = new();
        private readonly List<Modification> _cachedRemoved = new();

        public void Init(ObjectId placementId, IReadOnlyList<ModificationKey> keys)
        {
            PlacementId = placementId;
            _keys.Clear();
            _keys.AddRange(keys);
        }
        public override void Reset()
        {
            PlacementId = ObjectId.Null;
            _keys.Clear();
            _cachedRemoved.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            _cachedRemoved.Clear();
            foreach (var key in _keys)
            {
                _cachedRemoved.Add(placement.Modifications.GetValueOrDefault(key));
                placement.Modifications.Remove(key);
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var placement = (PrefabObject)(TargetScope ?? level.Game).Objects[PlacementId];
            for (var i = 0; i < _keys.Count; i++)
            {
                if (_cachedRemoved[i] != null) placement.Modifications[_keys[i]] = _cachedRemoved[i];
                else placement.Modifications.Remove(_keys[i]);
            }
        }
    }
}
