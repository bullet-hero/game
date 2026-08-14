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
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.Views.Values;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Inspector
{
    public class InspectorRectView : BaseInspectorObjectView<RectObject>
    {
        private readonly SelectionService _selection;
        private readonly ParentSelectorView _parentSelector;
        private readonly PrefabModeService _prefabModeService;
        private readonly EditorPanelsService _panels;

        private readonly Label _briefInfo;

        // A checkbox, not the old eye icon: RectObject.Active gates rendering AND collision, so the
        // control has to read as a state of the object rather than as "shown in the editor".

        private readonly Toggle _active;
        private readonly Button _selectParent;
        private readonly Button _parent;
        private readonly Button _delete;
        private readonly Button _openParentPrefab;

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

        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerChangedRunner;

        public InspectorRectView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SelectionService selection, ParentSelectorView parentSelector,
            PrefabModeService prefabModeService, EditorPanelsService panels,
            FrameSpanContextService spanContext, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _spanContext = spanContext;
            _selection = selection;
            _parentSelector = parentSelector;
            _prefabModeService = prefabModeService;
            _panels = panels;

            _briefInfo = root.Q<Label>("brief-info");

            _active = root.Q<Toggle>("inspector-active");
            _selectParent = root.Q<Button>("inspector-select-parent");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");
            _openParentPrefab = root.Q<Button>("inspector-open-parent-prefab");

            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");

            _span = new FrameSpanView(editorSettings.FrameSpanViewTemplate, editorSettings.DirtyFieldDelay);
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

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, editorSettings.DirtyFieldDelay);
            _layerChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged, editorSettings.DirtyFieldDelay);

            _nameOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-name-override"), Names.Name);
            _activeOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-active-override"), Names.Active);
            _parentOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-parent-override"), Names.ParentObjectId);

            // The span block is three rows tall, so the dot's own `align-self: center` would put it
            // level with End rather than with the field it describes. FrameSpanView owns a slot
            // centred on the Start+End pair instead - moving the dot there rather than restyling it
            // keeps every override dot in the inspector one identical control.
            var spanOverrideToggle = root.Q<Toggle>("inspector-span-override");
            if (spanOverrideToggle != null) _span.OverrideSlot?.Add(spanOverrideToggle);
            _spanOverride = new OverrideToggle(editor, operationPool, gameData, spanOverrideToggle, Names.SpanShort);
            _layerOverride = new OverrideToggle(editor, operationPool, gameData, root.Q<Toggle>("inspector-layer-override"), Names.Layer);
        }

        protected override void BindImpl()
        {
            RefreshFields();

            _active.SubscribeCallbackValue(OnActiveChanged).AddTo(BindDisposables);
            _selectParent.SubscribeCallback<ClickEvent>(OnSelectParentClicked).AddTo(BindDisposables);
            _parent.SubscribeCallback<ClickEvent>(OnParentClicked).AddTo(BindDisposables);
            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(BindDisposables);
            _openParentPrefab.SubscribeCallback<ClickEvent>(OnOpenParentPrefabClicked).AddTo(BindDisposables);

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
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            _briefInfo.text = $"id={Object.ObjectId.value} · pid={Object.ParentObjectId.value}";
            RefreshActive();
            _parent.text = GetParentText();
            _selectParent.SetEnabled(TryResolveSelectableParentId(out _) || IsUnparentedInPrefabMode());
            _parent.SetEnabled(true);
            _delete.SetEnabled(true);

            // A PrefabObject placement can't be swapped to/from another type via this generic
            // dropdown (it needs a PrefabId at creation, and carries a materialized subtree - see
            // OpLevelChangeObjectType's own guard) - shown, but disabled, rather than hidden, so its
            // type is still visible at a glance.
            var isPrefabObject = Object.GetModelType() == ObjectType.PrefabObject;
            _objectType.SetEnabled(!isPrefabObject);
            _objectType.SetValueWithoutNotify(_objectType.choices[(int)Object.GetModelType()]);
            _objectName.SetValueWithoutNotify(Object.Name);
            _span.Bind(Object.Span, _spanContext.GetParentSpan(Object), Object.ObjectId.value);
            _layer.SetValueWithoutNotify(Object.Layer);
            _globalLayer.SetValueWithoutNotify(LayerMath.GetGlobalLayer(Object, GameData.ActiveObjectScope));

            _nameOverride.Refresh(Object.ObjectId);
            _activeOverride.Refresh(Object.ObjectId);
            _parentOverride.Refresh(Object.ObjectId);
            _spanOverride.Refresh(Object.ObjectId);
            _layerOverride.Refresh(Object.ObjectId);

            RefreshOpenParentPrefab();
        }

        // Shown whenever there's a template this object leads into: either it's itself a placed
        // PrefabObject (same target template "Edit Prefab" in InspectorPrefabView's own leaf would
        // enter - offered here too for consistency, so the base fields section always has a way in
        // regardless of which foldout the author happens to be looking at), or it's a MATERIALIZED
        // CHILD of some other placement (its id appears as a value in that placement's own
        // ObjectIds) - lets the author jump straight into editing the template that produced it,
        // instead of first having to locate/select the placement itself.
        private void RefreshOpenParentPrefab()
        {
            var found = TryGetRelevantPlacement(out var placement);

            _openParentPrefab.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            if (found) _openParentPrefab.SetEnabled(_prefabModeService.CanEnter(placement));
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
                && PrefabMaterializer.TryFindOwningPlacement(GameData.ActiveObjectScope, Object.ObjectId, out placement);
        }

        private void OnActiveChanged(ChangeEvent<bool> evt)
        {
            if (evt.newValue == Object.Active) return;

            var operation = OperationPool.Get<OpLevelObjectActive>();
            operation.Init(Object.ObjectId, evt.newValue);
            Editor.Execute(operation, GameData);
        }
        private void OnObjectTypeChanged(ChangeEvent<string> evt)
        {
            // Defensive - the dropdown is disabled while bound to a PrefabObject (see RefreshFields)
            // so this shouldn't normally fire, but never build an OpLevelChangeObjectType targeting
            // PrefabObject either way (it doesn't support that type in either direction).
            if (Object.GetModelType() == ObjectType.PrefabObject) return;

            var targetType = (ObjectType)_objectType.index;
            if (targetType == ObjectType.PrefabObject) return;
            if (targetType == Object.GetModelType()) return;

            var objectId = Object.ObjectId;

            var operation = OperationPool.Get<OpLevelChangeObjectType>();
            operation.Init(objectId, targetType);
            Editor.Execute(operation, GameData);

            _selection.Deselect(objectId);
            _selection.Select(objectId);
        }
        private void OnParentClicked(ClickEvent evt)
        {
            _parentSelector.Open(Object.ObjectId, OnParentPicked);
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
            if (raw == ObjectId.Null || raw == ObjectId.PrefabRoot || raw == ObjectId.Camera || raw == ObjectId.LocalPlayer)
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
            if (newParentId == Object.ParentObjectId) return;

            var operation = OperationPool.Get<OpLevelObjectParent>();
            operation.Init(Object.ObjectId, newParentId);
            Editor.Execute(operation, GameData);
        }
        private string GetParentText()
        {
            var parentId = Object.ParentObjectId;
            if (parentId == ObjectId.Null) return "No Parent";
            if (parentId == ObjectId.PrefabRoot) return "Prefab Root";
            if (parentId == ObjectId.Camera) return "Camera";
            if (parentId == ObjectId.LocalPlayer) return "Local Player";

            return GameData.ActiveObjectScope.Objects.TryGetValue(parentId, out var parentObj)
                ? $"{parentObj.Name} ({parentObj.ObjectId})" : $"Parent {parentId}";
        }
        private void OnDeleteClicked(ClickEvent evt)
        {
            var objectId = Object.ObjectId;

            var operation = OperationPool.Get<OpLevelDeleteObject>();
            operation.Init(objectId);
            Editor.Execute(operation, GameData);

            _selection.Deselect(objectId);
        }

        private UniTask OnNameChanged(ChangeEvent<string> evt, CancellationToken token)
        {
            var operation = OperationPool.Get<OpLevelObjectName>();
            operation.Init(Object.ObjectId, _objectName.value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }
        // No clamping here: FrameSpan cannot represent an illegal lifetime in the first place,
        // and OpLevelObjectSpan fits the result into the parent object. Going past the level's
        // own end stays deliberately allowed for a root object.
        private void OnSpanChanged(FrameSpan span)
        {
            var operation = OperationPool.Get<OpLevelObjectSpan>();
            operation.Init(Object.ObjectId, span);
            Editor.Execute(operation, GameData);
        }
        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var operation = OperationPool.Get<OpLevelObjectLayer>();
            operation.Init(Object.ObjectId, ValueFieldClamp.Apply(_layer, LayerRange, "Object.Layer"));
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        private void RefreshActive() => _active.SetValueWithoutNotify(Object.Active);
    }
}
