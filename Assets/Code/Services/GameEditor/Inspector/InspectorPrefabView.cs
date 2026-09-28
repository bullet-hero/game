using System.Collections.Generic;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Shared;
using BH.Shared.Extensions;
using BH.Services.Root.Services;
using UniRx;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;

namespace BH.Services.GameEditor.Inspector
{
    // Right-panel "Object" tab leaf for a placed PrefabObject instance - mirrors
    // InspectorShapeView's "id-reference button + selector popup" shape for PrefabId, plus a
    // read-only listing of the placement's ObjectIds (inner -> materialized outer id) and
    // Modifications (per-instance field overrides) - Modification values are shown via plain
    // ToString(), no typed value renderer needed. Clicking a Modification row selects the object it
    // targets; each row's own "x" button (OpLevelObjectRemoveModifications, one-key list) and the
    // "Clear All" button (OpLevelObjectClearModifications) both target the placement itself so
    // LevelEditor.ResyncIfPrefabScoped resyncs it afterward, reverting the affected field(s) back to
    // the template's own value. "Edit Prefab" enters Prefab Mode (PrefabModeService).
    public class InspectorPrefabView : BaseInspectorObjectView<PrefabObject>
    {
        private readonly SearchPickerView _picker;
        private readonly PrefabModeService _prefabModeService;
        private readonly SelectionService _selection;
        private readonly ReferenceNameService _names;
        private readonly LevelPrefabsService _prefabs;
        private readonly PrefabFlattenService _prefabFlatten;
        private readonly UserLogger _logger;

        private readonly Foldout _foldout;
        private readonly Button _prefabId;
        private readonly Button _editPrefab;
        private readonly Button _saveClosePrefab;
        private readonly VisualElement _objectIdsList;
        private readonly VisualElement _modificationsList;
        private readonly Button _modificationsClear;
        private readonly Button _flatten;

        public InspectorPrefabView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SearchPickerView picker, PrefabModeService prefabModeService,
            SelectionService selection, ReferenceNameService names,
            LevelPrefabsService prefabs, PrefabFlattenService prefabFlatten, UserLogger logger, ILocalizedText loc,
            VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, loc, root)
        {
            _picker = picker;
            _prefabs = prefabs;
            _prefabFlatten = prefabFlatten;
            _logger = logger;
            _prefabModeService = prefabModeService;
            _selection = selection;
            _names = names;

            _foldout = root.Q<Foldout>("inspector-prefab-foldout");
            _prefabId = root.Q<Button>("inspector-prefab-id");
            _editPrefab = root.Q<Button>("inspector-prefab-edit");
            _saveClosePrefab = root.Q<Button>("inspector-prefab-save-close");
            _flatten = root.Q<Button>("inspector-prefab-flatten");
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
            _flatten.SubscribeCallback<ClickEvent>(OnFlattenClicked).AddTo(BindDisposables);
            RefreshOnEveryEdit(RefreshFields);
            _prefabModeService.ModeChanged.Subscribe(_ => RefreshFields()).AddTo(BindDisposables);
        }

        protected override void UnbindImpl()
        {
        }

        private void RefreshFields()
        {
            var objects = Objects;
            if (objects.Count == 0) return;

            var template = GameData.ValidLevel && Object.PrefabId.IsEnabled()
                                               && GameData.Level.Resources.Prefabs.TryGetValue(Object.PrefabId,
                                                   out var found)
                ? found
                : null;

            // A dangling id shows the id rather than "Select prefab object": the placement DOES
            // reference a template, it is the template that is gone, and the two states are not the
            // same thing to fix.
            var templateAgrees = MixedValue.AllEqual(objects, o => o.PrefabId);
            MixedValueUI.Write(_prefabId, !templateAgrees, Object.PrefabId.IsEnabled()
                ? _names.Format(Loc.Get("field_common_prefab"), Object.PrefabId)
                : Loc.Get("editor_picker_select-prefab-object"));

            // Only one of the two is ever shown: "Edit Prefab" enters Prefab Mode for THIS
            // placement; "Save & Close Prefab" exits it - showing while editing THIS placement
            // specifically (edits are already committed live through the normal operation/undo
            // system, "Save" here just names the action of closing back out, not a separate save
            // step). Sessions NEST, so "Edit Prefab" is live inside another one - what disables it
            // is CanEnter refusing this particular template (already open further out, or past the
            // inheritance limit), and it stays disabled rather than hidden because a button that
            // vanishes reads as the placement having lost its template.
            // Prefab Mode edits ONE template through ONE placement, so both buttons are single-
            // target by nature - a multi-selection has no answer for "which one am I editing".
            //
            // ActivePlacement is null-checked rather than assumed present while active: a session
            // opened from the resource list has no placement to attribute itself to (see
            // PrefabModeService.EnterPrefabMode(PrefabId)), and a nested placement selected inside
            // that session binds this view with IsActive already true.
            var isEditingThis = !IsMulti && _prefabModeService.IsActive
                                         && _prefabModeService.ActivePlacement is { } activePlacement
                                         && activePlacement.ObjectId == Object.ObjectId;
            _editPrefab.style.display = isEditingThis ? DisplayStyle.None : DisplayStyle.Flex;
            _editPrefab.SetEnabled(!IsMulti && template != null && _prefabModeService.CanEnter(Object));
            _saveClosePrefab.style.display = isEditingThis ? DisplayStyle.Flex : DisplayStyle.None;

            // Enabled on the whole binding rather than per object, since one press is one confirmed
            // decision (see OnFlattenClicked): if nothing bound can be flattened there is nothing to
            // confirm. PrefabFlattenService, not this view, is what "can be" means.
            var anyFlattenable = false;
            for (var i = 0; i < objects.Count && !anyFlattenable; i++)
                anyFlattenable = _prefabFlatten.CanFlatten(objects[i].ObjectId);
            _flatten.SetEnabled(anyFlattenable);

            // The two lists below are inherently per-placement - an id map and an override list read
            // as one placement's contents, and interleaving several would be unreadable. With more
            // than one bound they collapse to a count instead.
            _objectIdsList.Clear();
            _modificationsList.Clear();
            if (IsMulti)
            {
                var modifications = 0;
                for (var i = 0; i < objects.Count; i++) modifications += objects[i].Modifications.Count;

                _objectIdsList.Add(CreateRow($"{objects.Count} placements selected"));
                _modificationsList.Add(CreateRow($"{modifications} override(s) across {objects.Count} placements"));
                _modificationsClear.SetEnabled(modifications > 0);
                return;
            }

            foreach (var pair in Object.ObjectIds)
            {
                var innerName = template != null && template.Objects.TryGetValue(pair.Key, out var innerObj)
                    ? innerObj.Name
                    : "?";
                _objectIdsList.Add(CreateRow($"{innerName} ({pair.Key.value}) -> {pair.Value.value}"));
            }

            _modificationsClear.SetEnabled(Object.Modifications.Count > 0);

            foreach (var pair in Object.Modifications)
            {
                var innerName = template != null && template.Objects.TryGetValue(pair.Key.ObjectId, out var innerObj)
                    ? innerObj.Name
                    : "?";
                var mod = pair.Value;
                var text = $"{innerName} ({pair.Key.ObjectId.value}) . {FieldLabel(mod.Key)} = {mod.Value}";
                _modificationsList.Add(CreateModificationRow(text, pair.Key));
            }
        }

        // The number is what the file stores; the member name is what the author recognises, and
        // ModificationTable already holds the mapping for the rule-checked write. An id nothing
        // declares is shown as the raw number rather than hidden - an override addressed at a field
        // this build does not have is exactly what a person needs to see here.
        private static string FieldLabel(ModificationKey key)
        {
            var name = ModificationTable.PropertyOf(key.Field)?.Name ?? $"0x{key.Field:X4}";
            return key.Index == ModificationKey.WholeField ? name : $"{name}[{key.Index}]";
        }

        private static Label CreateRow(string text)
        {
            var label = new Label(text) { pickingMode = PickingMode.Ignore };
            label.AddToClassList("text1");
            label.style.fontSize = 22;
            label.style.whiteSpace = WhiteSpace.Normal;
            return label;
        }

        private VisualElement CreateModificationRow(string text, ModificationKey key)
        {
            var row = EditorSettings.Templates.ModificationItem.Instantiate();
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
            _picker.Open(SearchPickerRequest.For(SearchDomain.Prefab,
                SearchPayload.Of(Object.PrefabId),
                payload => OnPrefabPicked(payload.AsPrefabId())));
        }

        private void OnEditPrefabClicked(ClickEvent evt)
        {
            _prefabModeService.EnterPrefabMode(Object);
        }

        private void OnSaveClosePrefabClicked(ClickEvent evt)
        {
            _prefabModeService.ExitPrefabMode();
        }

        // NOT ExecuteForAll, unlike every other button here: the confirmation is what turns a
        // multi-selection into ONE decision, so the whole set is handed over at once and
        // PrefabFlattenService groups the operations behind that single answer. Running the dialog
        // per object would ask the same question N times.

        private void OnFlattenClicked(ClickEvent evt)
        {
            var objects = Objects;
            var ids = new List<ObjectId>(objects.Count);
            for (var i = 0; i < objects.Count; i++)
                ids.Add(objects[i].ObjectId);

            _prefabFlatten.RequestFlatten(ids);
        }

        private void OnClearModificationsClicked(ClickEvent evt)
        {
            ExecuteForAll<OpLevelObjectClearModifications>((operation, obj) =>
            {
                if (obj.Modifications.Count == 0) return false;
                operation.Init(obj.ObjectId);
                return true;
            });
        }

        private void OnDeleteModificationClicked(ModificationKey key)
        {
            var operation = OperationPool.Get<OpLevelObjectRemoveModifications>();
            operation.Init(Object.ObjectId, new[] { key });
            Editor.Execute(operation, GameData);
        }

        // TWO SHAPES, and which one runs is decided by whether the level can already reference the
        // template. The ordinary one is unchanged. The other is the picker's Library tier
        // (SearchOrigin.Library): those entries are in this DEVICE's prefab library and not in the
        // level, so choosing one has to import the resource as well - in the same undo step, since
        // the author made one decision. It is spelled out here rather than folded into ExecuteForAll
        // because that helper owns its whole group and every operation in it is the same type; this
        // is InspectorShapeView.OnShapePicked's shape, for the same reason.
        private void OnPrefabPicked(PrefabId prefabId)
        {
            if (!IsAlreadyInLevel(prefabId))
            {
                PickFromLibrary(prefabId).Forget();
                return;
            }

            ExecuteForAll<OpLevelObjectPrefabId>((operation, obj) =>
            {
                if (obj.PrefabId == prefabId) return false;
                operation.Init(obj.ObjectId, prefabId);
                return true;
            });
        }

        private async UniTaskVoid PickFromLibrary(PrefabId picked)
        {
            using var builder = Editor.BeginGroup(OperationPool, GameData);

            // The import may hand the template back under another id (a conflict answered "copy").
            var staged = await _prefabs.StageFromLibraryAsync(picked, builder);
            if (staged is not { } prefabId) return;

            var targets = Objects;
            for (var i = 0; i < targets.Count; i++)
            {
                var obj = targets[i];
                if (obj.PrefabId == prefabId) continue;

                builder.Add<OpLevelObjectPrefabId>().Init(obj.ObjectId, prefabId);
            }

            builder.Commit();
        }

        // PrefabId.Null takes this branch too, and has to: it is a placement referencing no template,
        // which is ordinary authored data and nothing to import.
        private bool IsAlreadyInLevel(PrefabId prefabId)
            => !prefabId.IsEnabled()
               || GameData.ValidLevel && GameData.Level.Resources.Prefabs.ContainsKey(prefabId);

        protected override void ShowImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.Flex);
        protected override void HideImpl() => _foldout.style.display = new StyleEnum<DisplayStyle>(DisplayStyle.None);
    }
}