using System;
using System.Collections.Generic;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.Primitives;
using BH.GameEditor;
using BH.GameEditor.Operations.Objects;
using BH.GameEditor.Services;
using BH.GamePlayer;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Utils;
using BH.Services.Root;
using BH.Services.Root.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Shared.Extensions;
using BH.Shared.Utils;
using UnityEngine.UIElements;
using SimpleUITK;
using UniRx;
using Unity.Collections;
using UnityEngine;
using UnityEngine.Pool;

using Entry = BH.Services.GameEditor.ViewsUnmanaged.FrameHierarchyEntry;
using ItemData = UnityEngine.UIElements.TreeViewItemData<BH.Services.GameEditor.ViewsUnmanaged.FrameHierarchyEntry>;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class FrameHierarchyView : View
    {
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly SelectionService _selection;
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly UserLogger _logger;
        private readonly OperationPool _operationPool;
        private readonly LevelEditor _editor;
        private readonly EditorSettings _editorSettings;
        
        private readonly Button _options;
        private readonly VisualElement _optionsWindow;
        private readonly Toggle _renderInframes;
        private readonly Button _optionsClose;

        private readonly TreeView _treeView;
        private readonly List<ItemData> _treeSource;
        private readonly Dictionary<ObjectId, Bind> _childrenRegistry;
        private readonly ObjectPool<List<ItemData>> _childrenPool;
        private readonly CompositeDisposable _disposables;

        // Guards OnSelectedIndexesChanged against its own programmatic TreeView mutations below
        // (OnAdd/OnRemove/OnFocusOut) - TreeView.AddToSelectionById/RemoveFromSelectionById/
        // ClearSelection all raise selectedIndicesChanged synchronously same as a real user click,
        // so without this a SelectionService-driven update would loop straight back into
        // _selection.Select/Deselect and re-trigger itself. Only a genuine click inside this
        // TreeView (which never sets this flag) should ever push a change back to SelectionService.
        private bool _suppressSelectionSync;

        public FrameHierarchyView(PlayerService playerService, LevelPlayer player, SelectionService selection,
            GameData gameData, PlayData playData, UserLogger logger, OperationPool operationPool, LevelEditor editor,
            LevelPlayerSettings playerSettings, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _playerService = playerService;
            _player = player;
            _selection = selection;
            _gameData = gameData;
            _playData = playData;
            _logger = logger;
            _operationPool = operationPool;
            _editor = editor;
            _editorSettings = editorSettings;

            _disposables = new CompositeDisposable(8);

            _options = Root.Q<Button>("options");
            _optionsWindow = Root.Q<VisualElement>("options-window");
            _renderInframes = Root.Q<Toggle>("render-inframes");
            _optionsClose = Root.Q<Button>("close-options-window");
            CloseWindowOptions();
            
            _treeView = Root.Q<TreeView>("frame-hierarchy-tree");
            _treeSource = new List<ItemData>(playerSettings.MaxFrameInstances);
            _childrenRegistry = new Dictionary<ObjectId, Bind>(playerSettings.MaxFrameInstances);
            _childrenPool = ObjectPoolFactory.CreateDefault(CreateList, GetList, null, null,
                playerSettings.MaxFrameInstances, playerSettings.MaxFrameInstances);
            
            _treeView.selectedIndicesChanged += OnSelectedIndexesChanged;
            _treeView.itemsChosen += OnItemsChosen;
            _treeView.bindItem = OnBindItem;
            _treeView.unbindItem = OnUnbindItem;
            _treeView.SetRootItems(_treeSource);
            return;

            List<ItemData> CreateList() => new();
            void GetList(List<ItemData> value) => value.Clear();
        }

        private void OnBindItem(VisualElement element, int index)
        {
            var name = element.Q<Label>("name");
            var visibleButton = element.Q<Button>("visible");
            var logoImage = element.Q<Image>("logo");
            
            var item = _treeView.GetItemDataForIndex<Entry>(index);
            name.text = item.Name;

            var type = item.Type;
            logoImage.style.backgroundImage = _editorSettings.ObjectTypeLogos[(int)type];
            
            var objectId = item.ObjectId;
            
            if (!objectId.IsValid())
            {
                visibleButton.style.display = DisplayStyle.None;

                // Fix: this row can be a RECYCLED element (TreeView virtualization) that previously
                // held a valid object with a registered click handler. Without clearing it here,
                // the early return below leaves that stale handler (capturing the OLD objectId)
                // permanently attached — if this same row later gets rebound to another valid
                // object, a SECOND handler gets registered on top of it, so a single click ends up
                // toggling visibility for two unrelated objects at once.
                if (visibleButton.userData is EventCallback<ClickEvent> staleHandler)
                {
                    visibleButton.UnregisterCallback(staleHandler);
                    visibleButton.userData = null;
                }
                return; // early quit for non-user objects
            }
            
            EventCallback<ClickEvent> clickHandler = _ =>
            {
                var visible = _gameData.ActiveObjectScope.Objects[objectId].Visible;
                var operation = _operationPool.Get<OpLevelObjectVisible>();
                operation.Init(objectId, !visible);
                _editor.Execute(operation, _gameData);
                
                visibleButton.style.backgroundImage = operation.Value
                    ? _editorSettings.VisibleEnable : _editorSettings.VisibleDisable;
            };
            
            {
                visibleButton.style.display = DisplayStyle.Flex;
                var visible = _gameData.ActiveObjectScope.Objects[objectId].Visible;
                visibleButton.style.backgroundImage = visible
                    ? _editorSettings.VisibleEnable : _editorSettings.VisibleDisable;
            }
            
            visibleButton.RegisterCallback(clickHandler);
            visibleButton.userData = clickHandler;
        }
        private void OnUnbindItem(VisualElement element, int index)
        {
            var name = element.Q<Label>("name");
            name.text = string.Empty;
            
            var visibleButton = element.Q<Button>("visible");
            if (visibleButton.userData is EventCallback<ClickEvent> handler)
            {
                visibleButton.UnregisterCallback(handler);
                visibleButton.userData = null;
            }
        }
        private void OnSelectedIndexesChanged(IEnumerable<int> indexes) // one click, selection
        {
            if (_suppressSelectionSync) return;

            var select = indexes.Select(idx => _treeView.GetItemDataForIndex<Entry>(idx).ObjectId);
            var newIds = new HashSet<ObjectId>(select);
            
            using var selectedIds = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            foreach (var id in selectedIds)
            {
                if (!newIds.Contains(id))
                    _selection.Deselect(id);
            }

            foreach (var id in newIds)
            {
                if (!_selection.IsSelected(id))
                    _selection.Select(id);
            }
        }
        private void OnItemsChosen(IEnumerable<object> objects) // double click
        {
            var entries = objects.Cast<Entry>().Select(e => e.Name);
            Debug.Log($"DoubleClick={string.Join(" | ", entries)}");
        }
        
        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _playerService.LevelSimulated.Subscribe(UpdateFrame).AddTo(_disposables);
            
            _options.SubscribeCallback<ClickEvent>(ToggleWindowOptions).AddTo(_disposables);
            _optionsClose.SubscribeCallback<ClickEvent>(CloseWindowOptions).AddTo(_disposables);
            _renderInframes.SubscribeCallback<ClickEvent>(OnRenderInframesUpdated).AddTo(_disposables);

            _selection.OnAdd.Subscribe(OnAdd).AddTo(_disposables);
            _selection.OnRemove.Subscribe(OnRemove).AddTo(_disposables);
            
            Root.SubscribeCallback<FocusOutEvent>(OnFocusOut).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            CloseWindowOptions();
            _suppressSelectionSync = true;
            _treeView.ClearSelection();
            _suppressSelectionSync = false;
        }

        private void OnAdd(ObjectId objectId)
        {
            // Fix: was a direct indexer access (_childrenRegistry[objectId]) — threw
            // KeyNotFoundException whenever SelectionService selected an objectId that isn't
            // part of the CURRENTLY simulated frame's hierarchy (e.g. selected from Timeline,
            // where an object can be selected outside the frame range shown here right now).
            //
            // objectId can also be a Prefab template's own inner id (selected via
            // PrefabTimelineView's content rows) - ids are only unique within their own scope (see
            // ObjectId's own doc comment), so it's translated through GameData.TryResolveFrameId to
            // the LEVEL-scope id _childrenRegistry is actually keyed by first, or an inner id that
            // numerically coincides with an unrelated level object's id would highlight that wrong
            // tree node instead.
            if (!_gameData.TryResolveFrameId(objectId, out var frameId)) return;
            if (!_childrenRegistry.TryGetValue(frameId, out var bind)) return;
            _suppressSelectionSync = true;
            _treeView.AddToSelectionById(bind.Data.id);
            _suppressSelectionSync = false;
        }
        private void OnRemove(ObjectId objectId)
        {
            if (!_gameData.TryResolveFrameId(objectId, out var frameId)) return;
            if (!_childrenRegistry.TryGetValue(frameId, out var bind)) return;
            _suppressSelectionSync = true;
            _treeView.RemoveFromSelectionById(bind.Data.id);
            _suppressSelectionSync = false;
        }

        private void ToggleWindowOptions(ClickEvent evt)
        {
            _optionsWindow.style.display = _optionsWindow.style.display.value == DisplayStyle.None
                ? DisplayStyle.Flex : DisplayStyle.None;
        }
        private void OpenWindowOptions(ClickEvent evt) => _optionsWindow.style.display = DisplayStyle.Flex;
        private void CloseWindowOptions(ClickEvent evt) => _optionsWindow.style.display = DisplayStyle.None;
        private void OpenWindowOptions() => _optionsWindow.style.display = DisplayStyle.Flex;
        private void CloseWindowOptions() => _optionsWindow.style.display = DisplayStyle.None;
        private void OnRenderInframesUpdated(ClickEvent evt) => ForceUpdateFrame();
        // Only visually clears the TreeView's own highlight when focus moves elsewhere - must NOT
        // flow back into SelectionService.Deselect (see _suppressSelectionSync), otherwise clicking
        // ANY unrelated UI (an Inspector field, a preset button, ...) would silently deselect
        // whatever object/keyframe is currently selected everywhere else in the editor.
        private void OnFocusOut(FocusOutEvent evt)
        {
            _suppressSelectionSync = true;
            _treeView.ClearSelection();
            _suppressSelectionSync = false;
        }

        private void ForceUpdateFrame() => UpdateFrame(true);
        private void UpdateFrame(bool frameChanged)
        {
            if (!_playData.levelInitialized) return;
            if (!frameChanged) return;
            
            // Clear
            foreach (var kvp in _childrenRegistry)
                _childrenPool.Release(kvp.Value.Children);
            _childrenRegistry.Clear();
            _treeSource.Clear();
            
            UpdateFramePrePass();
            UpdateFramePass();

            // SetRootItems rebuilds the TreeView's row identities from scratch every simulated
            // frame (this runs on basically every edit, not just structural ones) - the TreeView
            // resets ITS OWN selection state as a side effect, firing selectedIndicesChanged([])
            // once. Without suppressing, that one empty-selection notification cascades into
            // OnSelectedIndexesChanged deselecting whatever is actually selected in
            // SelectionService - reproducibly on the very next resimulate after a fresh selection
            // (e.g. right after adding the first Size keyframe on a Text object), never again
            // afterwards (the TreeView's selection is already empty by then, so no further change
            // to notify). Suppress the cascade, then explicitly resync the TreeView's visual
            // selection FROM SelectionService (see OnAdd) since the rebuild just wiped it.
            _suppressSelectionSync = true;
            _treeView.SetRootItems(_treeSource);
            _treeView.RefreshItems();
            _suppressSelectionSync = false;

            ResyncTreeSelection();
        }

        private void ResyncTreeSelection()
        {
            using var selectedIds = _selection.SelectedIds.ToNativeArray(Allocator.Temp);
            if (selectedIds.Length == 0) return;

            _suppressSelectionSync = true;
            foreach (var objectId in selectedIds)
            {
                if (_childrenRegistry.TryGetValue(objectId, out var bind))
                    _treeView.AddToSelectionById(bind.Data.id);
            }
            _suppressSelectionSync = false;
        }

        private void UpdateFramePrePass()
        {
            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var objectTypes = _gameData.LevelState.Instances.ObjectTypes;

            var renderInframes = _renderInframes.value;
            for (var i = FrameIndex.Reserved; i < instanceCount; i++)
            {
                var objectId = frameIds[i];
                var objectType = objectTypes[objectId];
                var type = GetType(objectId, objectType);
                if (!renderInframes && IsInframe(type)) continue;
                
                var name = $"{type.ToString()} - {objectId}"; // TODO replace to real name
                var entry = new Entry(type, objectId, name);
                
                var children = _childrenPool.Get();
                var data = new ItemData(objectId.value, entry, children);
                _childrenRegistry[objectId] = new Bind(data, children); // data for children pass
            }
            // additional for camera
            {
                var children = _childrenPool.Get();
                var cameraEntry = Entry.CreateCamera("Camera"); // TODO replace to localized language
                var cameraData = new ItemData(ObjectId.Camera.value, cameraEntry, children);
                _childrenRegistry[ObjectId.Camera] = new Bind(cameraData, children); // data for pass
            }
        }
        private void UpdateFramePass()
        {
            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var parentMap = _gameData.LevelState.Ids.Id2ParentId;
            
            for (var i = FrameIndex.Reserved; i < instanceCount; i++)
            {
                var objectId = frameIds[i];
                if (!_childrenRegistry.TryGetValue(objectId, out var bind)) // prepass not include everything
                    continue;
                
                var parentId = parentMap[objectId];
                if (_childrenRegistry.TryGetValue(parentId, out var bindParent)) // parent is optional
                    bindParent.Children.Add(bind.Data); // update data for parent children
                else _treeSource.Add(bind.Data); // otherwise it's a root element, core data for TreeView
            }
            // additional for camera
            {
                var bind = _childrenRegistry[ObjectId.Camera];
                _treeSource.Add(bind.Data);
            }
        }
        
        private static FrameHierarchyType GetType(ObjectId objectId, ObjectType type)
        {
            if (objectId == ObjectId.Camera) return FrameHierarchyType.Camera;
            if (objectId == ObjectId.LocalPlayer) return FrameHierarchyType.Player;
            if (objectId.IsValid()) return Entry.ConvertObject(type);
            if (objectId.IsInframe()) return Entry.ConvertInframe(type);
            throw new ArgumentOutOfRangeException(nameof(objectId));
        }

        private static bool IsInframe(FrameHierarchyType type)
        {
            return type is FrameHierarchyType.Inframe
                or FrameHierarchyType.TextureInframe
                or FrameHierarchyType.EffectInframe
                or FrameHierarchyType.TextInframe;
        }
        private struct Bind
        {
            public readonly ItemData Data;
            public readonly List<ItemData> Children;

            public Bind(ItemData data, List<ItemData> children)
            {
                Data = data;
                Children = children;
            }
        }
    }
    
    public enum FrameHierarchyType : byte
    {
        Object = 0,
        TextureObject = 1,
        EffectObject = 2,
        TextObject = 3,

        Inframe = 4,
        TextureInframe = 5,
        EffectInframe = 6,
        TextInframe = 7,

        Camera = 8,
        Player = 9,

        // A placement is always a real, persisted object (never created via the Inframe pool - see
        // BH.Core.Services.PrefabMaterializer) so there is no PrefabInframe counterpart.
        PrefabObject = 10,
    }
    
    public readonly struct FrameHierarchyEntry
    {
        public readonly FrameHierarchyType Type;
        public readonly ObjectId ObjectId;
        public readonly string Name;

        public FrameHierarchyEntry(FrameHierarchyType type, ObjectId objectId, string name)
        {
            Type = type;
            ObjectId = objectId;
            Name = name;
        }

        public static FrameHierarchyType Convert(ObjectType type, bool inframe)
        {
            if (inframe)
            {
                return type switch
                {
                    ObjectType.RectObject => FrameHierarchyType.Inframe,
                    ObjectType.TextureObject => FrameHierarchyType.TextureInframe,
                    ObjectType.EffectObject => FrameHierarchyType.EffectInframe,
                    ObjectType.TextObject => FrameHierarchyType.TextInframe,
                    // No PrefabInframe - see the enum's own comment. Falls back to the plain
                    // (non-inframe) row in the unexpected case this is ever hit.
                    ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                    _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
                };
            }
            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Object,
                ObjectType.TextureObject => FrameHierarchyType.TextureObject,
                ObjectType.EffectObject => FrameHierarchyType.EffectObject,
                ObjectType.TextObject => FrameHierarchyType.TextObject,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }
        public static FrameHierarchyType ConvertObject(ObjectType type)
        {
            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Object,
                ObjectType.TextureObject => FrameHierarchyType.TextureObject,
                ObjectType.EffectObject => FrameHierarchyType.EffectObject,
                ObjectType.TextObject => FrameHierarchyType.TextObject,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }
        public static FrameHierarchyType ConvertInframe(ObjectType type)
        {
            return type switch
            {
                ObjectType.RectObject => FrameHierarchyType.Inframe,
                ObjectType.TextureObject => FrameHierarchyType.TextureInframe,
                ObjectType.EffectObject => FrameHierarchyType.EffectInframe,
                ObjectType.TextObject => FrameHierarchyType.TextInframe,
                ObjectType.PrefabObject => FrameHierarchyType.PrefabObject,
                _ => throw new ArgumentOutOfRangeException(nameof(type), type, null)
            };
        }
        
        public static Entry CreateObject(ObjectId objectId, ObjectType objectType, string objectName)
        {
            var type = ConvertObject(objectType);
            return new Entry(type, objectId, objectName);
        }
        public static Entry CreateInframe(ObjectId objectId, ObjectType objectType, string objectName)
        {
            var type = ConvertInframe(objectType);
            return new Entry(type, objectId, objectName);
        }
        public static Entry CreateCamera(string cameraName)
        {
            return new Entry(FrameHierarchyType.Camera, ObjectId.Camera, cameraName);
        }
    }
}