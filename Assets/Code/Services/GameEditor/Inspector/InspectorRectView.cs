using System.Collections.Generic;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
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
        private readonly EditorPanelsService _panels;
        private readonly PrefabPackService _prefabPack;

        private readonly BriefInfoView _brief;

        // A checkbox, not the old eye icon: RectObject.Active gates rendering AND collision, so the
        // control has to read as a state of the object rather than as "shown in the editor".

        private readonly Toggle _active;
        private readonly Button _selectParent;
        private readonly Button _parent;
        private readonly Button _delete;
        private readonly Button _openParentPrefab;
        private readonly Button _packPrefab;

        private readonly DropdownField _objectType;
        private readonly TextField _objectName;

        private readonly FrameSpanView _span;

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
        private readonly ILocalizedText _loc;

        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerChangedRunner;

        public InspectorRectView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SelectionService selection, SearchPickerView picker,
            PrefabModeService prefabModeService, EditorPanelsService panels,
            PrefabPackService prefabPack,
            FrameSpanContextService spanContext, ILocalizedText loc, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _spanContext = spanContext;
            _loc = loc;
            _selection = selection;
            _picker = picker;
            _prefabModeService = prefabModeService;
            _panels = panels;
            _prefabPack = prefabPack;

            _brief = new BriefInfoView(root, loc);

            _active = root.Q<Toggle>("inspector-active");
            _selectParent = root.Q<Button>("inspector-select-parent");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");
            _openParentPrefab = root.Q<Button>("inspector-open-parent-prefab");
            _packPrefab = root.Q<Button>("inspector-pack-prefab");

            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");

            _span = new FrameSpanView(editorSettings.Templates.FrameSpanView,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay)
            {
                FramerateSource = () => GameData.ValidLevel ? GameData.Level.Settings.Fps : 0,
            };
            root.Q<VisualElement>("inspector-span")?.Add(_span);
            _layer = root.Q<IntegerField>("inspector-layer");
            _globalLayer = root.Q<IntegerField>("inspector-global-layer");

            _objectName.isDelayed = true;
            _layer.isDelayed = true;
            // The Layer field comes from EditorScreen.uxml, so it cannot be swapped for a
            // BoundedIntFieldRow without editing that file - the bound is applied on commit and
            // shown on hover instead. _globalLayer is read-only (LayerMath's parent-chain sum), so
            // it is deliberately left alone: its value is derived, not authored.
            ValueFieldClamp.SetRangeTooltip(_layer, LayerRange);

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);
            _layerChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged,
                gameData.Settings.GameEditor.Interface.DirtyFieldDelay);

            _nameOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-name-override"), ModificationFields.Name);
            _activeOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-active-override"), ModificationFields.Active);
            _parentOverride = new OverrideToggle(editor, operationPool, gameData,
                root.Q<Toggle>("inspector-parent-override"), ModificationFields.ParentObjectId);

            // The span block is three rows tall, so the dot's own `align-self: center` would put it
            // level with End rather than with the field it describes. FrameSpanView owns a slot
            // centred on the Start+End pair instead - moving the dot there rather than restyling it
            // keeps every override dot in the inspector one identical control.
            var spanOverrideToggle = root.Q<Toggle>("inspector-span-override");
            if (spanOverrideToggle != null) _span.OverrideSlot?.Add(spanOverrideToggle);
            _spanOverride = new OverrideToggle(editor, operationPool, gameData, spanOverrideToggle, ModificationFields.Span);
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
            _openParentPrefab.SubscribeCallback<ClickEvent>(OnOpenParentPrefabClicked).AddTo(BindDisposables);
            _packPrefab.SubscribeCallback<ClickEvent>(OnPackPrefabClicked).AddTo(BindDisposables);

            _objectType.SubscribeCallbackValue(OnObjectTypeChanged).AddTo(BindDisposables);
            _objectName.SubscribeCallbackValue(_nameChangedRunner.CallAsync).AddTo(BindDisposables);
            _span.ValueChanged.Subscribe(OnSpanChanged).AddTo(BindDisposables);
            _layer.SubscribeCallbackValue(_layerChangedRunner.CallAsync).AddTo(BindDisposables);

            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }

        protected override void UnbindImpl()
        {
            _nameChangedRunner.Cancel();
            _span.Unbind();
            _layerChangedRunner.Cancel();
            _brief.Clear();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _brief.Dispose();
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            // The bound objects can be gone by the time this runs: LevelEditor fires AnyApplied
            // synchronously, and InspectorView's rebind is scheduled for the next frame, so a delete
            // lands here first. Objects re-resolves by id, so "gone" reads as an empty set.
            var objects = Objects;
            if (objects.Count == 0) return;

            _brief.Set(BriefInfoFormatter.ForObjects(objects, GameData?.ActiveObjectScope));

            RefreshActive();

            var parentAgrees = MixedValue.AllEqual(objects, o => o.ParentObjectId);
            MixedValueUI.Write(_parent, !parentAgrees, GetParentText());
            _parent.SetEnabled(true);
            _delete.SetEnabled(true);

            // Both of these lead somewhere singular - one parent to select, one template to open -
            // so a multi-selection has no answer for them.
            _selectParent.SetEnabled(!IsMulti && (TryResolveSelectableParentId(out _) || IsUnparentedInPrefabMode()));

            // A PrefabObject placement can't be swapped to/from another type via this generic
            // dropdown (it needs a PrefabId at creation, and carries a materialized subtree - see
            // OpLevelChangeObjectType's own guard) - shown, but disabled, rather than hidden, so its
            // type is still visible at a glance. With several selected, one placement among them is
            // enough to disable it: the operation refuses that object either way.
            var anyPrefabObject = false;
            for (var i = 0; i < objects.Count; i++)
                if (objects[i].GetModelType() == ObjectType.PrefabObject)
                    anyPrefabObject = true;

            var typeAgrees = MixedValue.TryGetCommon(objects, o => o.GetModelType(), out var commonType);
            _objectType.SetEnabled(!anyPrefabObject);
            _objectType.SetValueWithoutNotify(_objectType.choices[(int)commonType]);
            MixedValueUI.Set(_objectType, !typeAgrees);

            MixedValueUI.Write(_objectName, !MixedValue.AllEqual(objects, o => o.Name), Object.Name);

            _span.Bind(Object.Span, _spanContext.GetParentSpan(Object), Object.ObjectId.value);
            _span.SetMixed(SpanMixedMask(objects),
                !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredStart),
                !MixedValue.AllEqual(objects, o => o.Span.IsAnchoredEnd));

            MixedValueUI.Write(_layer, !MixedValue.AllEqual(objects, o => o.Layer), Object.Layer);
            MixedValueUI.Write(_globalLayer,
                !MixedValue.AllEqual(objects, o => LayerMath.GetGlobalLayer(o, GameData.ActiveObjectScope)),
                LayerMath.GetGlobalLayer(Object, GameData.ActiveObjectScope));

            _nameOverride.Refresh(ObjectIds);
            _activeOverride.Refresh(ObjectIds);
            _parentOverride.Refresh(ObjectIds);
            _spanOverride.Refresh(ObjectIds);
            _layerOverride.Refresh(ObjectIds);

            RefreshOpenParentPrefab();
            RefreshPackPrefab();
        }

        private static ValueMixedMask SpanMixedMask(IReadOnlyList<RectObject> objects)
            => MixedValue.Mask(objects,
                o => o.Span.StartFrame,
                o => o.Span.EndFrame,
                o => o.Span.FrameDuration);

        // Shown whenever there's a template this object leads into: either it's itself a placed
        // PrefabObject (same target template "Edit Prefab" in InspectorPrefabView's own leaf would
        // enter - offered here too for consistency, so the base fields section always has a way in
        // regardless of which foldout the author happens to be looking at), or it's a MATERIALIZED
        // CHILD of some other placement (its id appears as a value in that placement's own
        // ObjectIds) - lets the author jump straight into editing the template that produced it,
        // instead of first having to locate/select the placement itself.
        private void RefreshOpenParentPrefab()
        {
            // Leads somewhere singular - one template to open - so a multi-selection has no answer.
            var found = TryGetRelevantPlacement(out var placement) && !IsMulti;

            _openParentPrefab.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            if (found) _openParentPrefab.SetEnabled(_prefabModeService.CanEnter(placement));
        }

        // On the base fields section rather than in the Prefab foldout, because it is offered for
        // EVERY object type - a rect, a shape, a text and a whole multi-selection are all packable,
        // and only the placement they become is a prefab. PrefabPackService, not this view, is what
        // "packable" means: a copy some other placement owns is refused there.
        private void RefreshPackPrefab()
        {
            _packPrefab.SetEnabled(_prefabPack.HasPackableSelection);
        }

        private void OnPackPrefabClicked(ClickEvent evt)
        {
            _prefabPack.PackSelection();
        }

        private bool TryGetRelevantPlacement(out PrefabObject placement)
        {
            if (Object is PrefabObject self)
            {
                placement = self;
                return true;
            }

            placement = null;
            return GameData.ValidLevel
                   && PrefabMaterializer.TryFindOwningPlacement(GameData.ActiveObjectScope, Object.ObjectId,
                       out placement);
        }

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

            // The objects are REPLACED by the change, so every view bound to them has to rebind -
            // re-asserting the same ids is what drives that (see SelectionService.ReaffirmSelection).
            _selection.ReaffirmSelection();
        }

        private void OnParentClicked(ClickEvent evt)
        {
            var inPrefabMode = GameData.ActivePrefabId != null;

            // Prefab Root and Camera are mutually exclusive by scope, not merely both offered:
            // ObjectId.PrefabRoot only means anything inside a template, and the camera is a
            // level-global reserved object with no meaning inside one. Both resolve like No Parent
            // once materialized - see PrefabMaterializer.RemapParents.
            var options = new List<SearchFixedOption>(2)
            {
                new("editor_inspector-parent_btn", SearchPayload.Of(ObjectId.Null),
                    Object.ParentObjectId == ObjectId.Null,
                    $"object is {Object.Span.StartFrame}-{Object.Span.LastFrame}"),
            };

            if (inPrefabMode)
            {
                options.Add(new SearchFixedOption("editor_search-option_prefab-root",
                    SearchPayload.Of(ObjectId.PrefabRoot),
                    Object.ParentObjectId == ObjectId.PrefabRoot, "this placement's own root"));
            }
            else
            {
                options.Add(new SearchFixedOption("editor_search-option_camera", SearchPayload.Of(ObjectId.Camera),
                    Object.ParentObjectId == ObjectId.Camera, "the level-global camera object"));
            }

            _picker.Open(new SearchPickerRequest(
                SearchQuery.Locked(SearchDomain.Object).WithExcludedSubtree(Object.ObjectId),
                SearchPayload.Of(Object.ParentObjectId),
                payload => OnParentPicked(payload.AsObjectId()),
                "Select Parent",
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

            // No real object to select (the template's own virtual root, see
            // PrefabTimelineView's own header comment) - deselect (same as clicking root itself in
            // PrefabTimelineView) and jump to the "Prefab" tab instead, which represents that root.
            if (IsUnparentedInPrefabMode())
            {
                _prefabModeService.RequestClearHighlight();
                _panels.SetRightPanelTab(RightPanelTab.Prefab);
            }
        }

        // True (with the concrete id to select) when Object's ParentObjectId refers to something
        // actually selectable - a real object. Null/PrefabRoot means either "no parent" (level scope)
        // or "the template's own virtual root" (Prefab Mode) - the latter has no real id at all, by
        // design (see PrefabTimelineView's own header comment), so there's nothing to select either
        // way. Camera/LocalPlayer are reserved runtime-only slots with nothing to select in the editor.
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

        // The bound object is a template-scoped, top-level object (parented to the virtual root -
        // see TryResolveSelectableParentId's own comment) while Prefab Mode is editing that same
        // template - the one case where "Select Parent" has somewhere meaningful to go (the "Prefab"
        // tab) despite there being no real parent object.
        private bool IsUnparentedInPrefabMode()
        {
            return GameData.ActivePrefabId != null
                   && (Object.ParentObjectId == ObjectId.Null || Object.ParentObjectId == ObjectId.PrefabRoot);
        }

        private void OnOpenParentPrefabClicked(ClickEvent evt)
        {
            if (!TryGetRelevantPlacement(out var placement)) return;
            _prefabModeService.EnterPrefabMode(placement);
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

        // THE RESERVED PARENTS CARRY THEIR ID TOO, exactly as a real one does. They are objects with
        // stable ids (-1, -2, -3), and printing an ordinary parent as "Name (7)" while the camera
        // read as a bare word made them look like a different KIND of thing rather than three
        // objects the format reserves. No Parent is the one without a number, because Null is the
        // absence of an id rather than an id of its own.
        //
        // The names come from the picker's own option keys, so the button and the window that
        // filled it read the same in every language.
        private string GetParentText()
        {
            var parentId = Object.ParentObjectId;
            if (parentId == ObjectId.Null) return _loc.Get("editor_inspector-parent_btn");
            if (parentId == ObjectId.PrefabRoot) return Reserved("editor_search-option_prefab-root");
            if (parentId == ObjectId.Camera) return Reserved("editor_search-option_camera");
            if (parentId == ObjectId.LocalPlayer) return Reserved("editor_search-option_local-player");

            return GameData.ActiveObjectScope.Objects.TryGetValue(parentId, out var parentObj)
                ? $"{parentObj.Name} ({parentObj.ObjectId})"
                : $"Parent {parentId}";

            string Reserved(string key) => $"{_loc.Get(key)} ({parentId})";
        }

        private void OnDeleteClicked(ClickEvent evt)
        {
            // Deselect BEFORE executing, same ordering and same reason as DeleteSelectionService:
            // AnyApplied fires synchronously and SelectionService.ReaffirmSelection re-emits OnAdd
            // for whatever is still selected, which would be objects the delete just removed.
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

        // No clamping here: FrameSpan cannot represent an illegal lifetime in the first place,
        // and OpLevelObjectSpan fits the result into the parent object. Going past the level's
        // own end stays deliberately allowed for a root object.
        // Absolute, not relative: the field the author typed is what every target gets. Shifting a
        // whole selection by a delta is the timeline drag's job (OpLevelObjectMove), and folding the
        // two into one control would make the same number mean two different things.
        private void OnSpanChanged(FrameSpan span)
        {
            ExecuteForAll<OpLevelObjectSpan>((operation, obj) =>
            {
                if (obj.Span.Equals(span)) return false;
                operation.Init(obj.ObjectId, span);
                return true;
            });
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