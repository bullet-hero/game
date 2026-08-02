using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    // Right-panel "Object" tab leaf for a placed PrefabObject instance - mirrors
    // InspectorTextureView's "id-reference button + selector popup" shape for PrefabId, plus a
    // read-only listing of the placement's ObjectIds (inner -> materialized outer id) and
    // Modifications (per-instance field overrides) - Modification values are shown via plain
    // ToString(), no typed value renderer needed. Clicking a Modification row selects the object it
    // targets; each row's own "x" button (OpLevelObjectRemoveModifications, one-key list) and the
    // "Clear All" button (OpLevelObjectClearModifications) both target the placement itself so
    // LevelEditor.ResyncIfPrefabScoped resyncs it afterward, reverting the affected field(s) back to
    // the template's own value. "Edit Prefab" enters Prefab Mode (PrefabModeService).
    public class InspectorPrefabView : BaseInspectorObjectView<PrefabObject>
    {
        private readonly PrefabSelectorView _prefabSelector;
        private readonly PrefabModeService _prefabModeService;
        private readonly SelectionService _selection;

        private readonly Foldout _foldout;
        private readonly Button _prefabId;
        private readonly Button _editPrefab;
        private readonly Button _saveClosePrefab;
        private readonly VisualElement _objectIdsList;
        private readonly VisualElement _modificationsList;
        private readonly Button _modificationsClear;

        public InspectorPrefabView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, PrefabSelectorView prefabSelector, PrefabModeService prefabModeService,
            SelectionService selection, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _prefabSelector = prefabSelector;
            _prefabModeService = prefabModeService;
            _selection = selection;

            _foldout = root.Q<Foldout>("inspector-prefab-foldout");
            _prefabId = root.Q<Button>("inspector-prefab-id");
            _editPrefab = root.Q<Button>("inspector-prefab-edit");
            _saveClosePrefab = root.Q<Button>("inspector-prefab-save-close");
            _objectIdsList = root.Q<VisualElement>("inspector-prefab-object-ids");
            _modificationsList = root.Q<VisualElement>("inspector-prefab-modifications");
            _modificationsClear = root.Q<Button>("inspector-prefab-modifications-clear");

            Hide();
        }

        protected override void BindImpl()
        {
            RefreshFields();
            _prefabId.SubscribeCallback<ClickEvent>(OnPrefabIdClicked).AddTo(BindDisposables);
            _editPrefab.SubscribeCallback<ClickEvent>(OnEditPrefabClicked).AddTo(BindDisposables);
            _saveClosePrefab.SubscribeCallback<ClickEvent>(OnSaveClosePrefabClicked).AddTo(BindDisposables);
            _modificationsClear.SubscribeCallback<ClickEvent>(OnClearModificationsClicked).AddTo(BindDisposables);
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
            _prefabModeService.ModeChanged.Subscribe(_ => RefreshFields()).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            var template = GameData.ValidLevel && Object.PrefabId.IsEnabled()
                && GameData.Level.Resources.Prefabs.TryGetValue(Object.PrefabId, out var found) ? found : null;

            _prefabId.text = template != null
                ? (string.IsNullOrEmpty(template.Name) ? Object.PrefabId.ToString() : template.Name)
                : "Select prefab object";

            // Only one of the two is ever shown: "Edit Prefab" enters Prefab Mode for THIS
            // placement; "Save & Close Prefab" exits it - showing while editing THIS placement
            // specifically (edits are already committed live through the normal operation/undo
            // system, "Save" here just names the action of closing back out, not a separate save
            // step). Nested Prefab Mode isn't supported (see PrefabModeService.CanEnter), so "Edit
            // Prefab" stays disabled (not hidden) while ANY OTHER placement is being edited.
            var isEditingThis = _prefabModeService.IsActive && _prefabModeService.ActivePlacement.ObjectId == Object.ObjectId;
            _editPrefab.style.display = isEditingThis ? DisplayStyle.None : DisplayStyle.Flex;
            _editPrefab.SetEnabled(template != null && !_prefabModeService.IsActive);
            _saveClosePrefab.style.display = isEditingThis ? DisplayStyle.Flex : DisplayStyle.None;

            _objectIdsList.Clear();
            foreach (var pair in Object.ObjectIds)
            {
                var innerName = template != null && template.Objects.TryGetValue(pair.Key, out var innerObj)
                    ? innerObj.Name : "?";
                _objectIdsList.Add(CreateRow($"{innerName} ({pair.Key.value}) -> {pair.Value.value}"));
            }

            _modificationsClear.SetEnabled(Object.Modifications.Count > 0);

            _modificationsList.Clear();
            foreach (var pair in Object.Modifications)
            {
                var innerName = template != null && template.Objects.TryGetValue(pair.Key.ObjectId, out var innerObj)
                    ? innerObj.Name : "?";
                var mod = pair.Value;
                var text = $"{innerName} ({pair.Key.ObjectId.value}) . {mod.Key.Path} = {mod.Value}";
                _modificationsList.Add(CreateModificationRow(text, pair.Key));
            }
        }

        private static Label CreateRow(string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text1");
            label.style.fontSize = 14;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private VisualElement CreateModificationRow(string text, ModificationKey key)
        {
            var row = EditorSettings.ModificationItemTemplate.Instantiate();
            var label = row.Q<Label>("text");
            label.text = text;
            label.RegisterCallback<ClickEvent>(_ => OnModificationRowClicked(key));
            row.Q<Button>("delete").clicked += () => OnDeleteModificationClicked(key);
            return row;
        }

        // Plain manual selection, like clicking the object anywhere else (3D scene/timeline/
        // hierarchy) - not folded into undo (see EditorExtensions.ExecuteAndSelect, which is only
        // for selection that happens as a side effect of an actual operation).
        private void OnModificationRowClicked(ModificationKey key)
        {
            if (!Object.ObjectIds.TryGetValue(key.ObjectId, out var outerId)) return;
            _selection.DeselectAll();
            _selection.Select(outerId);
        }

        private void OnPrefabIdClicked(ClickEvent evt)
        {
            _prefabSelector.Open(Object.PrefabId, OnPrefabPicked);
        }
        private void OnEditPrefabClicked(ClickEvent evt)
        {
            _prefabModeService.EnterPrefabMode(Object);
        }
        private void OnSaveClosePrefabClicked(ClickEvent evt)
        {
            _prefabModeService.ExitPrefabMode();
        }
        private void OnClearModificationsClicked(ClickEvent evt)
        {
            if (Object.Modifications.Count == 0) return;

            var operation = OperationPool.Get<OpLevelObjectClearModifications>();
            operation.Init(Object.ObjectId);
            Editor.Execute(operation, GameData);
        }
        private void OnDeleteModificationClicked(ModificationKey key)
        {
            var operation = OperationPool.Get<OpLevelObjectRemoveModifications>();
            operation.Init(Object.ObjectId, new[] { key });
            Editor.Execute(operation, GameData);
        }
        private void OnPrefabPicked(PrefabId prefabId)
        {
            if (prefabId == Object.PrefabId) return;

            var operation = OperationPool.Get<OpLevelObjectPrefabId>();
            operation.Init(Object.ObjectId, prefabId);
            Editor.Execute(operation, GameData);
        }

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}
