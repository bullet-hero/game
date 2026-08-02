using System.Collections.Generic;
using BH.GameEditor;
using BH.GameEditor.Base;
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
    // given paths; unchecking it reverts (removes) ALL of them in one undo step via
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
        private readonly string[] _paths;

        private PrefabObject _placement;
        private readonly List<ModificationKey> _keys = new();

        public OverrideToggle(LevelEditor editor, OperationPool operationPool, GameData gameData, Toggle toggle, params string[] paths)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _toggle = toggle;
            _paths = paths;

            _toggle.AddToClassList("override-toggle");
            _toggle.RegisterValueChangedCallback(OnValueChanged);
        }

        public void Refresh(ObjectId objectId)
        {
            _placement = null;
            _keys.Clear();
            var hasOverride = false;

            foreach (var path in _paths)
            {
                var found = ModificationRecorder.TryFind(_gameData.ActiveObjectScope, objectId, path,
                    out var placement, out var key, out _);
                if (placement != null) _placement = placement; // same object every path - same placement
                if (!found) continue;

                _keys.Add(key);
                hasOverride = true;
            }

            _toggle.SetEnabled(_placement != null);
            _toggle.SetValueWithoutNotify(hasOverride);
        }

        private void OnValueChanged(ChangeEvent<bool> evt)
        {
            if (evt.newValue)
            {
                _toggle.SetValueWithoutNotify(false); // no "create" action - revert the visual
                return;
            }
            if (_placement == null || _keys.Count == 0) return;

            var operation = _operationPool.Get<OpLevelObjectRemoveModifications>();
            operation.Init(_placement.ObjectId, _keys);
            _editor.Execute(operation, _gameData);
        }
    }
}
