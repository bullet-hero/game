using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GameEditor;
using BH.GameEditor.Base;
using BH.GameEditor.Operations;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Inspector.Contextual;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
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

        private readonly Button _visible;
        private readonly Button _selectParent;
        private readonly Button _parent;
        private readonly Button _delete;
        private readonly Button _openParentPrefab;

        private readonly DropdownField _objectType;
        private readonly TextField _objectName;

        private readonly IntegerField _startFrame;
        private readonly IntegerField _endFrame;
        private readonly IntegerField _layer;
        private readonly IntegerField _globalLayer;

        private readonly AsyncRunner<ChangeEvent<string>> _nameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _startFrameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _endFrameChangedRunner;
        private readonly AsyncRunner<ChangeEvent<int>> _layerChangedRunner;

        public InspectorRectView(LevelEditor editor, OperationPool operationPool, EditorSettings editorSettings,
            GameData gameData, SelectionService selection, ParentSelectorView parentSelector,
            PrefabModeService prefabModeService, EditorPanelsService panels, VisualElement root)
            : base(editor, operationPool, editorSettings, gameData, root)
        {
            _selection = selection;
            _parentSelector = parentSelector;
            _prefabModeService = prefabModeService;
            _panels = panels;

            _briefInfo = root.Q<Label>("brief-info");

            _visible = root.Q<Button>("inspector-visible");
            _selectParent = root.Q<Button>("inspector-select-parent");
            _parent = root.Q<Button>("inspector-parent-btn");
            _delete = root.Q<Button>("inspector-delete");
            _openParentPrefab = root.Q<Button>("inspector-open-parent-prefab");

            _objectType = root.Q<DropdownField>("inspector-type");
            _objectName = root.Q<TextField>("inspector-name");

            _startFrame = root.Q<IntegerField>("inspector-start-frame");
            _endFrame = root.Q<IntegerField>("inspector-end-frame");
            _layer = root.Q<IntegerField>("inspector-layer");
            _globalLayer = root.Q<IntegerField>("inspector-global-layer");

            _objectName.isDelayed = true;
            _startFrame.isDelayed = true;
            _endFrame.isDelayed = true;
            _layer.isDelayed = true;

            _nameChangedRunner = new AsyncRunner<ChangeEvent<string>>(OnNameChanged, editorSettings.DirtyFieldDelay);
            _startFrameChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnStartFrameChanged, editorSettings.DirtyFieldDelay);
            _endFrameChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnEndFrameChanged, editorSettings.DirtyFieldDelay);
            _layerChangedRunner = new AsyncRunner<ChangeEvent<int>>(OnLayerChanged, editorSettings.DirtyFieldDelay);
        }

        protected override void BindImpl()
        {
            RefreshFields();

            _visible.SubscribeCallback<ClickEvent>(OnVisibleClicked).AddTo(BindDisposables);
            _selectParent.SubscribeCallback<ClickEvent>(OnSelectParentClicked).AddTo(BindDisposables);
            _parent.SubscribeCallback<ClickEvent>(OnParentClicked).AddTo(BindDisposables);
            _delete.SubscribeCallback<ClickEvent>(OnDeleteClicked).AddTo(BindDisposables);
            _openParentPrefab.SubscribeCallback<ClickEvent>(OnOpenParentPrefabClicked).AddTo(BindDisposables);

            _objectType.SubscribeCallbackValue(OnObjectTypeChanged).AddTo(BindDisposables);
            _objectName.SubscribeCallbackValue(_nameChangedRunner.CallAsync).AddTo(BindDisposables);
            _startFrame.SubscribeCallbackValue(_startFrameChangedRunner.CallAsync).AddTo(BindDisposables);
            _endFrame.SubscribeCallbackValue(_endFrameChangedRunner.CallAsync).AddTo(BindDisposables);
            _layer.SubscribeCallbackValue(_layerChangedRunner.CallAsync).AddTo(BindDisposables);
            
            Editor.AnyApplied.Subscribe(OnOperationApplied).AddTo(BindDisposables);
        }
        protected override void UnbindImpl()
        {
            _nameChangedRunner.Cancel();
            _startFrameChangedRunner.Cancel();
            _endFrameChangedRunner.Cancel();
            _layerChangedRunner.Cancel();
        }

        private void OnOperationApplied(LevelEditorOperation operation) => RefreshFields();

        private void RefreshFields()
        {
            _briefInfo.text = $"id={Object.ObjectId.value} · pid={Object.ParentObjectId.value}";
            RefreshVisibleIcon();
            _parent.text = GetParentText();
            _selectParent.SetEnabled(TryResolveSelectableParentId(out _));

            // The placement's own row (see PrefabTimelineView/GameData.ActivePlacement) lives in
            // its own host scope, never in ActiveObjectScope (the template being edited through
            // it) - ParentSelectorView.Open indexes ActiveObjectScope.Objects directly and would
            // throw KeyNotFoundException for it. Simplest correct behavior: just don't offer
            // re-parenting for this selection at all, rather than teaching the picker about a
            // second scope for a single edge case.
            var isActivePlacement = GameData.ActivePlacement != null && Object.ObjectId == GameData.ActivePlacement.ObjectId;
            _parent.SetEnabled(!isActivePlacement);
            // Deleting root FROM its own Prefab Timeline (the tab whose whole local coordinate
            // space it anchors) doesn't make sense - disabled there specifically. Deleting the
            // same placement from anywhere else (a different tab happens to have it bound, e.g.
            // right after Exiting Prefab Mode) is a normal, allowed delete - see
            // DeleteSelectionService's identical Delete-key-path logic, including exiting Prefab
            // Mode first when applicable.
            _delete.SetEnabled(!isActivePlacement || !_panels.IsPrefabTimelineActive);

            // A PrefabObject placement can't be swapped to/from another type via this generic
            // dropdown (it needs a PrefabId at creation, and carries a materialized subtree - see
            // OpLevelChangeObjectType's own guard) - shown, but disabled, rather than hidden, so its
            // type is still visible at a glance.
            var isPrefabObject = Object.GetModelType() == ObjectType.PrefabObject;
            _objectType.SetEnabled(!isPrefabObject);
            _objectType.SetValueWithoutNotify(_objectType.choices[(int)Object.GetModelType()]);
            _objectName.SetValueWithoutNotify(Object.Name);
            _startFrame.SetValueWithoutNotify(Object.StartFrame);
            _endFrame.SetValueWithoutNotify(Object.EndFrame);
            _layer.SetValueWithoutNotify(Object.Layer);
            _globalLayer.SetValueWithoutNotify(LayerMath.GetGlobalLayer(Object, GameData.ActiveObjectScope));

            RefreshOpenParentPrefab();
        }

        // Shown whenever the bound object is a MATERIALIZED CHILD of some prefab placement (its id
        // appears as a value in that placement's own ObjectIds) - lets the author jump straight into
        // editing the template that produced it, instead of first having to locate/select the
        // placement itself. The placement's own row (see PrefabTimelineView) is never its own
        // child, so this never fires for it.
        private void RefreshOpenParentPrefab()
        {
            PrefabObject placement = null;
            var found = GameData.ValidLevel
                && PrefabMaterializer.TryFindOwningPlacement(GameData.ActiveObjectScope, Object.ObjectId, out placement);

            _openParentPrefab.style.display = found ? DisplayStyle.Flex : DisplayStyle.None;
            if (found) _openParentPrefab.SetEnabled(_prefabModeService.CanEnter(placement));
        }

        private void OnVisibleClicked(ClickEvent evt)
        {
            var operation = OperationPool.Get<OpLevelObjectVisible>();
            operation.Init(Object.ObjectId, !Object.Visible);
            Editor.Execute(operation, GameData);
            RefreshVisibleIcon();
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
            if (!TryResolveSelectableParentId(out var parentId)) return;
            _selection.DeselectAll();
            _selection.Select(parentId);
        }
        // True (with the concrete id to select) when Object's ParentObjectId refers to something
        // actually selectable - a real object, or (Null/PrefabRoot while inside a Prefab template)
        // the active placement itself, since both resolve to it at materialization time (see
        // PrefabMaterializer.RemapParents). Camera/LocalPlayer are reserved runtime-only slots with
        // nothing to select in the editor; Null outside Prefab Mode genuinely means "no parent".
        private bool TryResolveSelectableParentId(out ObjectId parentId)
        {
            var raw = Object.ParentObjectId;
            if (raw == ObjectId.Null || raw == ObjectId.PrefabRoot)
            {
                if (GameData.ActivePlacement != null)
                {
                    parentId = GameData.ActivePlacement.ObjectId;
                    return true;
                }
                parentId = ObjectId.Null;
                return false;
            }
            if (raw == ObjectId.Camera || raw == ObjectId.LocalPlayer)
            {
                parentId = ObjectId.Null;
                return false;
            }
            parentId = raw;
            return true;
        }
        private void OnOpenParentPrefabClicked(ClickEvent evt)
        {
            if (!PrefabMaterializer.TryFindOwningPlacement(GameData.ActiveObjectScope, Object.ObjectId, out var placement)) return;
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

            // Reachable only when _delete is actually enabled (see RefreshFields) - i.e. never for
            // root while its own Prefab Timeline is active. Deleting it from elsewhere still needs
            // Prefab Mode exited first, or PrefabTimelineView/GameData.ActivePlacement would keep
            // pointing at an object that's about to stop existing.
            if (GameData.ActivePlacement != null && objectId == GameData.ActivePlacement.ObjectId)
                _prefabModeService.ExitPrefabMode();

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
        // Clamped so the object always keeps at least FrameRules.MinFrameLength (1 frame) of
        // lifetime and never starts before FrameRules.MinFrame (0) - going past the level's own
        // FrameLength on the other end is intentionally allowed/not clamped here.
        private UniTask OnStartFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var newStart = Mathf.Clamp(_startFrame.value, FrameRules.MinFrame, Object.EndFrame - FrameRules.MinFrameLength);
            if (newStart == Object.StartFrame)
            {
                _startFrame.SetValueWithoutNotify(newStart);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectStartFrame>();
            operation.Init(Object.ObjectId, newStart);
            Editor.Execute(operation, GameData);
            _startFrame.SetValueWithoutNotify(newStart);
            return UniTask.CompletedTask;
        }
        private UniTask OnEndFrameChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var newEnd = Mathf.Max(_endFrame.value, Object.StartFrame + FrameRules.MinFrameLength);
            if (newEnd == Object.EndFrame)
            {
                _endFrame.SetValueWithoutNotify(newEnd);
                return UniTask.CompletedTask;
            }

            var operation = OperationPool.Get<OpLevelObjectEndFrame>();
            operation.Init(Object.ObjectId, newEnd);
            Editor.Execute(operation, GameData);
            _endFrame.SetValueWithoutNotify(newEnd);
            return UniTask.CompletedTask;
        }
        private UniTask OnLayerChanged(ChangeEvent<int> evt, CancellationToken token)
        {
            var operation = OperationPool.Get<OpLevelObjectLayer>();
            operation.Init(Object.ObjectId, _layer.value);
            Editor.Execute(operation, GameData);
            return UniTask.CompletedTask;
        }

        private void RefreshVisibleIcon()
        {
            _visible.style.backgroundImage = Object.Visible ? EditorSettings.VisibleEnable : EditorSettings.VisibleDisable;
        }
    }
}
