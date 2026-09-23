using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Models
{
    // Small reusable "override status" checkbox attached next to one or more related Inspector
    // fields (usually one, e.g. Layer - occasionally several that are edited together as one
    // logical field, e.g. Text Alignment's Horizontal+Vertical) - checked when the bound object (a
    // materialized Prefab child) currently has a per-instance Modification override for ANY of the
    // given fields; unchecking it reverts (removes) ALL of them in one undo step via
    // OpLevelObjectRemoveModifications. There's no "create an override" action from this control -
    // an override only ever comes from an actual field edit, so checking an unchecked box is
    // immediately reverted back to unchecked. Disabled (not hidden) whenever the bound object isn't
    // currently a materialized child of some placement (plain objects, objects edited while inside
    // Prefab Mode) - see ModificationRecorder.TryFind.
    public class OverrideToggle
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Toggle _toggle;
        private readonly int[] _fields;

        private readonly ObjectId[] _singleId = new ObjectId[1];
        private readonly List<ModificationKey> _keys = new();
        // Batched by ObjectId rather than by the placement itself: a PrefabObject's own GetHashCode
        // walks its whole Modifications/ObjectIds tables, which is a deep hash paid per revert for
        // an identity a single int already answers.
        private readonly HashSet<ObjectId> _batchedPlacements = new();

        // One entry per (placement, key) actually found across the bound objects. A multi-selection
        // can straddle several placements, so unchecking has to remove overrides from each of them -
        // and it must still be ONE undo step, which is what the group is for.
        private readonly List<(PrefabObject placement, ModificationKey key)> _found = new();
        private bool _anyPlacement;

        public OverrideToggle(LevelEditor editor, OperationPool operationPool, GameData gameData, Toggle toggle, params int[] fields)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _toggle = toggle;
            _fields = fields;

            _toggle.AddToClassList("override-toggle");
            _toggle.RegisterValueChangedCallback(OnValueChanged);
        }

        public void Refresh(ObjectId objectId)
        {
            _singleId[0] = objectId;
            Refresh(_singleId);
        }

        /// <summary>
        /// Checked when EVERY bound object carries an override, mixed when only some do, unchecked
        /// when none does - the same three-way reading every other multi-editable field gets, since
        /// "some of them are overridden" is neither of the two boolean answers.
        /// </summary>
        public void Refresh(IReadOnlyList<ObjectId> objectIds)
        {
            _found.Clear();
            _anyPlacement = false;

            var scope = _gameData.ActiveObjectScope;
            var owners = _editor.GetPlacementOwners(scope);
            var overridden = 0;
            for (var i = 0; i < objectIds.Count; i++)
            {
                var hasOverride = false;
                foreach (var field in _fields)
                {
                    var found = ModificationRecorder.TryFind(scope, objectIds[i], field, owners,
                        out var placement, out var key, out _);
                    if (placement != null) _anyPlacement = true;
                    if (!found) continue;

                    _found.Add((placement, key));
                    hasOverride = true;
                }
                if (hasOverride) overridden++;
            }

            _toggle.SetEnabled(_anyPlacement);
            _toggle.SetValueWithoutNotify(overridden > 0);
            MixedValueUI.Set(_toggle, overridden > 0 && overridden < objectIds.Count);
        }

        private void OnValueChanged(ChangeEvent<bool> evt)
        {
            if (evt.newValue)
            {
                _toggle.SetValueWithoutNotify(false); // no "create" action - revert the visual
                return;
            }
            if (_found.Count == 0) return;

            // Grouped by placement first: OpLevelObjectRemoveModifications takes one placement and
            // its keys, and a selection straddling several placements needs one operation per
            // placement - all of them still a single undo step.
            using var group = _editor.BeginGroup(_operationPool, _gameData);
            for (var i = 0; i < _found.Count; i++)
            {
                var placement = _found[i].placement;
                if (!_batchedPlacements.Add(placement.ObjectId)) continue;

                _keys.Clear();
                for (var j = i; j < _found.Count; j++)
                    if (_found[j].placement == placement) _keys.Add(_found[j].key);

                group.Add<OpLevelObjectRemoveModifications>().Init(placement.ObjectId, _keys);
            }
            _batchedPlacements.Clear();
            group.Commit();
        }
    }
}
