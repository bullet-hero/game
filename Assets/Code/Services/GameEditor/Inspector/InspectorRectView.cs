using System.Collections.Generic;
using System.Threading;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Composites.Fields;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Models.Search;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Brief;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using BH.Services.Shared.Search.Models;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorRectView : BaseInspectorObjectView<RectObject>
    {
        private readonly SelectionService _selection;
        private readonly SearchPickerView _picker;
        private readonly PrefabModeService _prefabModeService;
        private readonly LevelPrefabsService _levelPrefabs;

        private readonly BriefInfoView _brief;

        // A checkbox, not the old eye icon: RectObject.Active gates rendering AND collision, so the
        // control has to read as a state of the object rather than as "shown in the editor".

        private readonly Toggle _active;
        private readonly Button _selectParent;
        private readonly Button _parent;
        private readonly Button _delete;

        private readonly DropdownField _objectType;
        private readonly TextField _objectName;

        private readonly FrameSpanView _span;
        private readonly VisualElement _spanBlock;
        private readonly VisualElement _spanRow;

        private static readonly ValueRange FrameDurationRange =
            ValueRange.Of(FrameRules.MinFrameDuration, PrefabRules.MaxFrameDuration);

        // A template root's length is the template's: this row takes the hidden span row's place and writes
        // the same operation as the Prefab tab's Frame Length field (Docs/Editor/PREFAB_MODE.md).
        private readonly IntegerField _rootLength;
        private readonly VisualElement _rootLengthRow;

        private static readonly ValueRange LayerRange =
            ValueRange.Of(ValueRules.MinLayer, ValueRules.MaxLayer);

        private readonly IntegerField _layer;
        private readonly IntegerField _globalLayer;

        private readonly OverrideToggle _nameOverride;
        private readonly OverrideToggle _activeOverride;
        private readonly OverrideToggle _parentOverride;
        private readonly OverrideToggle _spanOverride;
        private readonly OverrideToggle _layerOverride;

        private readonly FrameSpanContextService _spanContext;

        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _rootLengthChangedRunner;

        public InspectorRectView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SelectionService selection, SearchPickerView picker,
            PrefabModeService prefabModeService, LevelPrefabsService levelPrefabs,
            FrameSpanContextService spanContext, ILocalizedText loc, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, loc, root)
        {
            _spanContext = spanContext;
            _selection = selection;
            _picker = picker;
            _prefabModeService = prefabModeService;
            _levelPrefabs = levelPrefabs;

            _brief = new BriefInfoView(root, loc);

            _active = root.Q<Toggle>("inspector-active");
            _selectParent = root.Q<Button>("inspector-select-parent");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");

            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");

            _span = new FrameSpanView(editorSettings.Templates.FrameSpanView,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay)
            {
                FramerateSource = () => GameData.ValidLevel ? GameData.Level.Settings.Fps : 0,
            };
            _spanBlock = root.Q<VisualElement>("inspector-span");
            _spanBlock?.Add(_span);
            _spanRow = root.Q<VisualElement>("inspector-span-row");
            _rootLength = root.Q<IntegerField>("inspector-root-length");
            _rootLengthRow = root.Q<VisualElement>("inspector-root-length-row");
            _layer = root.Q<IntegerField>("inspector-layer");
            _globalLayer = root.Q<IntegerField>("inspector-global-layer");

            _objectName.isDelayed = true;
            _layer.isDelayed = true;
            _rootLength.isDelayed = true;
            ValueFieldClamp.SetRangeTooltip(_rootLength, FrameDurationRange);
            // The Layer field is authored in EditorScreen.uxml, so no BoundedIntFieldRow: the bound is
            // applied on commit and shown on hover. _globalLayer is derived (LayerMath) and stays read-only.
            ValueFieldClamp.SetRangeTooltip(_layer, LayerRange);

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _layerChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _rootLengthChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnRootLengthChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _nameOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-name-override"), ModificationFields.Name);
            _activeOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-active-override"), ModificationFields.Active);
            _parentOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-parent-override"), ModificationFields.ParentObjectId);

            // The span block is three rows tall, so the dot sits in FrameSpanView's slot centred on Start+End
            // instead of being restyled: every override dot stays one identical control.
            var spanOverrideToggle = root.Q<Toggle>("inspector-span-override");
            if (spanOverrideToggle != null) _span.OverrideSlot?.Add(spanOverrideToggle);
            // One dot, two fields: Span keys a materialized child's override, PlacementDuration a placement's
            // own length.
            _spanOverride = new OverrideToggle(editor, operationPool, gameData, spanOverrideToggle,
                ModificationFields.Span, ModificationFields.PlacementDuration);
            _layerOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-layer-override"), ModificationFields.Layer);
        }

        protected override void BindImpl()
        {
            RefreshFields();

            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(BindDisposables);
            _selectParent.SubscribeCallback<ClickEvent>(OnSelectParentClicked).AddTo(BindDisposables);
            _parent.SubscribeCallback<ClickEvent>(OnParentClicked).AddTo(BindDisposables);
            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(BindDisposables);

            _objectType.SubscribeCallbackValue(OnObjectTypeChanged).AddTo(BindDisposables);
            _objectName.SubscribeCallbackValue(_nameChangedRunner.CallAsync).AddTo(BindDisposables);
            _span.ValueChanged.Subscribe(OnSpanChanged).AddTo(BindDisposables);
            _layer.SubscribeCallbackValue(_layerChangedRunner.CallAsync).AddTo(BindDisposables);
            _rootLength.SubscribeCallbackValue(_rootLengthChangedRunner.CallAsync).AddTo(BindDisposables);

            RefreshOnEveryEdit(RefreshFields);
        }

        protected override void UnbindImpl()
        {
            _nameChangedRunner.Cancel();
            _span.Unbind();
            _layerChangedRunner.Cancel();
            _rootLengthChangedRunner.Cancel();
            _brief.Clear();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _brief.Dispose();
        }

        private void RefreshFields()
        {
            // The bound objects can be gone by the time this runs: LevelEditor fires AnyApplied
            // synchronously, and InspectorView's rebind is scheduled for the next frame, so a delete
            // lands here first. Objects re-resolves by id, so "gone" reads as an empty set.
            var objects = Objects;
            if (objects.Count == 0) return;

            _brief.Set(BriefInfoFormatter.ForObjects(objects, GameData?.ActiveObjectScope));

            RefreshActive();

            // A template root is not reparentable or deletable: the buttons are off, and the operations
            // refuse it too (OpLevelObjectParent, OpLevelDeleteObject) - the affordance is never the only
            // guard.
            var isRoot = FrameSpanContextService.IsTemplateRoot(Object);

            var parentAgrees = MixedValue.AllEqual(objects, o => o.ParentObjectId);
            MixedValueUI.Write(_parent, !parentAgrees, GetParentText());
            _parent.SetEnabled(!isRoot);
            _delete.SetEnabled(!isRoot);

            // Leads somewhere singular - one parent to select - so a multi-selection has no answer.
            _selectParent.SetEnabled(!isRoot && !IsMulti
                                             && (TryResolveSelectableParentId(out _) || IsUnparentedInPrefabMode()));

            // A placement's type is not swappable (OpLevelChangeObjectType's guard): the dropdown is shown
            // disabled so its type stays visible, and one placement among several disables it.
            var anyPrefabObject = false;
            for (var i = 0; i < objects.Count; i++)
                if (objects[i].GetModelType() == ObjectType.PrefabObject)
                    anyPrefabObject = true;

            var typeAgrees = MixedValue.TryGetCommon(objects, o => o.GetModelType(), out var commonType);
            _objectType.SetEnabled(!anyPrefabObject);
            _objectType.SetValueWithoutNotify(_objectType.choices[(int)commonType]);
            MixedValueUI.Set(_objectType, !typeAgrees);

            MixedValueUI.Write(_objectName, !MixedValue.AllEqual(objects, o => o.Name), Object.Name);

            // The root gets NO span block (not a disabled one): its span is read by nothing and no parent
            // exists for an anchor to follow. Frame Length takes its place (PREFAB_MODE.md); _objectType is
            // shown disabled instead.
            if (_spanRow != null)
                _spanRow.style.display = isRoot ? DisplayStyle.None : DisplayStyle.Flex;

            RefreshRootLength(isRoot);

            if (isRoot)
            {
                _span.Unbind();
            }
            else
            {
                _span.Bind(Object.Span, _spanContext.GetParentSpan(Object), Object.ObjectId.value);
                _span.SetMixed(SpanMixedMask(objects),
                    !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredStart),
                    !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredEnd));

                // A placement's length is typeable: OpLevelObjectSpan records the written duration as a
                // (PrefabRoot, PlacementDuration) override; removing it in the Modifications list resets it.
                _span.SetLengthEditable(true);
            }

            // Both are pinned on a root and nothing reads either (RulePrefabRootFixed): Active is
            // always true and Layer always 0, because a PLACEMENT owns both. Read-only rather than
            // hidden - unlike the span, these two do say something true about what the root is.
            _active.SetEnabled(!isRoot);
            _layer.SetEnabled(!isRoot);

            MixedValueUI.Write(_layer, !MixedValue.AllEqual(objects, o => o.Layer), Object.Layer);
            MixedValueUI.Write(_globalLayer,
                !MixedValue.AllEqual(objects, o => LayerMath.GetGlobalLayer(o, GameData.ActiveObjectScope)),
                LayerMath.GetGlobalLayer(Object, GameData.ActiveObjectScope));

            _nameOverride.Refresh(ObjectIds);
            _activeOverride.Refresh(ObjectIds);
            _parentOverride.Refresh(ObjectIds);
            _spanOverride.Refresh(ObjectIds);
            _layerOverride.Refresh(ObjectIds);
        }

        // Single-target: the template's length is one number. The template is read out of PrefabModeService,
        // since a RectObject does not know which Prefab owns it as its root.
        private void RefreshRootLength(bool isRoot)
        {
            if (_rootLengthRow == null) return;

            var prefab = _prefabModeService.ActivePrefab;
            var shown = isRoot && !IsMulti && prefab != null;
            _rootLengthRow.style.display = shown ? DisplayStyle.Flex : DisplayStyle.None;
            if (shown) _rootLength.SetValueWithoutNotify(prefab.Root.Span.FrameDuration);
        }

        private static ValueMixedMask SpanMixedMask(IReadOnlyList<RectObject> objects)
            => MixedValue.Mask(objects,
                o => o.Span.StartFrame,
                o => o.Span.EndFrame,
                o => o.Span.FrameDuration);

        // There is no "open parent prefab" button: the way in is the Prefab tab's Edit Prefab and the prefab
        // resource list. The orphan key editor_inspector-open-parent_prefab stays in the string table.

        // Every handler below skips PER TARGET rather than returning early on the representative:
        // "they are all already 8" is the only case worth skipping, and checking only the first
        // object would suppress a legitimate "make them all 8" whenever the first one already was.
        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            var value = evt.newValue;
            ExecuteForAll<OpLevelObjectActive>((operation, obj) =>
            {
                if (obj.Active == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
        }

        private void OnObjectTypeChanged(ChangeEvent<string> evt)
        {
            var targetType = (ObjectType)_objectType.index;
            if (targetType == ObjectType.PrefabObject) return;

            ExecuteForAll<OpLevelChangeObjectType>((operation, obj) =>
            {
                // Never build an OpLevelChangeObjectType targeting a PrefabObject - that type is
                // unsupported in either direction. The dropdown is already disabled when the
                // selection holds one; this is the defensive half.
                var current = obj.GetModelType();
                if (current == ObjectType.PrefabObject || current == targetType) return false;

                operation.Init(obj.ObjectId, targetType);
                return true;
            });
        }

        private void OnParentClicked(ClickEvent evt)
        {
            var inPrefabMode = GameData.ActivePrefabId != null;

            // One option for two ids inside a template: an unset parent resolves to ObjectId.PrefabRoot, so
            // the row writes PrefabRoot and reads as current for either. Outside, No Parent and Camera
            // differ, and are mutually exclusive by scope (Docs/Editor/PREFAB_MODE.md).
            var options = new List<SearchFixedOption>(2);

            if (inPrefabMode)
            {
                options.Add(new SearchFixedOption("editor_search-option_prefab-root",
                    SearchPayload.Of(ObjectId.PrefabRoot),
                    Object.ParentObjectId == ObjectId.PrefabRoot
                    || Object.ParentObjectId == ObjectId.Null,
                    "editor_search-option_prefab-root-note"));
            }
            else
            {
                options.Add(new SearchFixedOption("editor_inspector-parent_btn",
                    SearchPayload.Of(ObjectId.Null),
                    Object.ParentObjectId == ObjectId.Null,
                    "editor_search-option_object-span",
                    Object.Span.StartFrame, Object.Span.LastFrame));
                options.Add(new SearchFixedOption("editor_search-option_camera", SearchPayload.Of(ObjectId.Camera),
                    Object.ParentObjectId == ObjectId.Camera, "editor_search-option_camera-note"));
            }

            _picker.Open(new SearchPickerRequest(
                SearchQuery.Locked(SearchDomain.Object)
                    .WithExcludedSubtree(Object.ObjectId)
                    .WithDepthFit(Object.ObjectId),
                SearchPayload.Of(Object.ParentObjectId),
                payload => OnParentPicked(payload.AsObjectId()),
                Loc.Get("editor_picker_select-parent"),
                options));
        }

        private void OnSelectParentClicked(ClickEvent evt)
        {
            if (TryResolveSelectableParentId(out var parentId))
            {
                _selection.DeselectAll();
                _selection.Select(parentId);
                return;
            }

            // The template's root is selectable, so an object at the top level selects Prefab.Root rather
            // than clearing: it takes the ordinary scope-relative Select path.
            if (IsUnparentedInPrefabMode())
            {
                _selection.DeselectAll();
                _selection.Select(ObjectId.PrefabRoot);
            }
        }

        // True (with the id) when ParentObjectId can be selected DIRECTLY. Null is no parent; PrefabRoot is
        // handled by IsUnparentedInPrefabMode (SelectionService cannot reach it); Camera/LocalPlayer have no
        // editor object.
        private bool TryResolveSelectableParentId(out ObjectId parentId)
        {
            var raw = Object.ParentObjectId;
            if (raw == ObjectId.Null || raw == ObjectId.PrefabRoot || raw == ObjectId.Camera ||
                raw == ObjectId.LocalPlayer)
            {
                parentId = ObjectId.Null;
                return false;
            }

            parentId = raw;
            return true;
        }

        // The bound object is a template-scoped, top-level object - parented to Prefab.Root, whether
        // it says so or leaves the reference unset - while Prefab Mode is editing that same template.
        // The one case where "Select Parent" has a target that SelectionService cannot select.
        private bool IsUnparentedInPrefabMode()
        {
            return GameData.ActivePrefabId != null
                   && (Object.ParentObjectId == ObjectId.Null || Object.ParentObjectId == ObjectId.PrefabRoot);
        }

        private void OnParentPicked(ObjectId newParentId)
        {
            ExecuteForAll<OpLevelObjectParent>((operation, obj) =>
            {
                // Reparenting an object onto itself is the one no-op a multi-selection can actually
                // produce, by picking a parent that is itself part of the selection.
                if (obj.ObjectId == newParentId || obj.ParentObjectId == newParentId) return false;
                operation.Init(obj.ObjectId, newParentId);
                return true;
            });
        }

        // The reserved parents print their ids (-1, -2, -3) like a real one; No Parent has none. The names
        // come from the picker's own option keys, so the button and the window read the same in every
        // language.
        private string GetParentText()
        {
            var parentId = Object.ParentObjectId;

            // READ AS THE ROOT, not as "no parent" - the button has to say what the object is
            // actually attached to, and inside a template an unset reference is attached to the
            // root. Same collapse the picker makes, so the button and the window agree.
            if (parentId == ObjectId.Null && GameData.ActivePrefabId != null)
                parentId = ObjectId.PrefabRoot;

            if (parentId == ObjectId.Null) return Loc.Get("editor_inspector-parent_btn");
            if (parentId == ObjectId.PrefabRoot) return Reserved("editor_search-option_prefab-root");
            if (parentId == ObjectId.Camera) return Reserved("editor_search-option_camera");
            if (parentId == ObjectId.LocalPlayer) return Reserved("editor_search-option_local-player");

            return GameData.ActiveObjectScope.Objects.TryGetValue(parentId, out var parentObj)
                ? $"{parentObj.Name} ({parentObj.ObjectId})"
                // Not in this scope - the id is all there is to name it by.
                : Loc.Get("editor_inspector_parent-id", parentId.ToString());

            string Reserved(string key) => $"{Loc.Get(key)} ({parentId})";
        }

        private void OnDeleteClicked(ClickEvent evt)
        {
            // Deselect BEFORE executing, same ordering and same reason as DeleteSelectionService:
            // AnyApplied fires synchronously and SelectionService.ReaffirmSelection replays whatever
            // is still selected, which would be objects the delete just removed.
            var targets = new List<RectObject>(Objects);
            var ids = new List<ObjectId>(ObjectIds);
            foreach (var id in ids) _selection.Deselect(id);

            Editor.ExecuteForEach<OpLevelDeleteObject, RectObject>(OperationPool, GameData, targets,
                (operation, obj) => operation.Init(obj.ObjectId));
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            var value = _objectName.value;
            ExecuteForAll<OpLevelObjectName>((operation, obj) =>
            {
                if (obj.Name == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        // No clamping: FrameSpan cannot hold an illegal lifetime and OpLevelObjectSpan fits it into the
        // parent; a root object may pass the level's end. Absolute, not a delta: shifting a selection is the
        // timeline drag's job (OpLevelObjectMove).
        private void OnSpanChanged(FrameSpan span)
        {
            ExecuteForAll<OpLevelObjectSpan>((operation, obj) =>
            {
                if (obj.Span.Equals(span)) return false;
                operation.Init(obj.ObjectId, span);
                return true;
            });
        }

        // NOT ExecuteForAll, unlike every handler around it: this writes a RESOURCE-level field on
        // the template, not a field on each selected object, so there is exactly one target however
        // many objects are bound (and the row is hidden unless the root is the only one).
        private UniTask OnRootLengthChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            if (_prefabModeService.ActivePrefab is not { } prefab) return UniTask.CompletedTask;

            var value = ValueFieldClamp.Apply(_rootLength, FrameDurationRange, "Prefab.Root.Span");
            if (value == prefab.Root.Span.FrameDuration) return UniTask.CompletedTask;

            _levelPrefabs.SetFrameDuration(prefab.PrefabId, value);
            return UniTask.CompletedTask;
        }

        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var value = ValueFieldClamp.Apply(_layer, LayerRange, "Object.Layer");
            ExecuteForAll<OpLevelObjectLayer>((operation, obj) =>
            {
                if (obj.Layer == value) return false;
                operation.Init(obj.ObjectId, value);
                return true;
            });
            return UniTask.CompletedTask;
        }

        private void RefreshActive()
        {
            var agrees = MixedValue.TryGetCommon(Objects, o => o.Active, out var common);
            MixedValueUI.Write(_active, !agrees, common);
        }
    }
}