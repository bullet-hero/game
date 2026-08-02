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
    // Small reusable "override status" checkbox attached next to an individual Inspector field -
    // checked when the bound object (a materialized Prefab child) currently has a per-instance
    // Modification override for this exact field path; unchecking it reverts (removes) that
    // override via OpLevelObjectRemoveModification. There's no "create an override" action from
    // this control - an override only ever comes from an actual field edit, so checking an
    // unchecked box is immediately reverted back to unchecked. Disabled (not hidden) whenever the
    // bound object isn't currently a materialized child of some placement (plain objects, objects
    // edited while inside Prefab Mode) - see ModificationRecorder.TryFind.
    public class OverrideToggle
    {
        private readonly LevelEditor _editor;
        private readonly OperationPool _operationPool;
        private readonly GameData _gameData;
        private readonly Toggle _toggle;
        private readonly string _path;

        private PrefabObject _placement;
        private ModificationKey _key;

        public OverrideToggle(LevelEditor editor, OperationPool operationPool, GameData gameData, Toggle toggle, string path)
        {
            _editor = editor;
            _operationPool = operationPool;
            _gameData = gameData;
            _toggle = toggle;
            _path = path;

            _toggle.AddToClassList("override-toggle");
            _toggle.RegisterValueChangedCallback(OnValueChanged);
        }

        public void Refresh(ObjectId objectId)
        {
            var hasOverride = ModificationRecorder.TryFind(_gameData.ActiveObjectScope, _gameData.Level.Game, objectId, _path,
                out _placement, out _key, out _);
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
            if (_placement == null) return;

            var operation = _operationPool.Get<OpLevelObjectRemoveModification>();
            operation.Init(_placement.ObjectId, _key);
            _editor.Execute(operation, _gameData);
        }
    }
}
