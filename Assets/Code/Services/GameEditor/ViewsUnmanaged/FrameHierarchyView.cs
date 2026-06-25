using System;
using System.Collections.Generic;
using BH.GamePlayer;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Utils;
using UnityEngine.UIElements;
using SimpleUITK;
using UniRx;
using UnityEngine.Pool;

using TreeData = UnityEngine.UIElements.TreeViewItemData<string>;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public enum FrameHierarchyType : byte
    {
        Object = 0,
        Inframe = 1,
        Camera = 2,
    }
    
    public class FrameHierarchyView : View
    {
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly EditorSettings _editorSettings;

        private readonly TreeView _treeView;
        private readonly List<TreeData> _treeSource;
        private readonly Dictionary<int, (TreeData, List<TreeData>)> _childrenRegistry;
        private readonly ObjectPool<List<TreeData>> _childrenPool;
        private readonly CompositeDisposable _disposables;
        
        public FrameHierarchyView(PlayerService playerService, LevelPlayer player, GameData gameData, PlayData playData,
            LevelPlayerSettings playerSettings, EditorSettings editorSettings, VisualElement root) : base(root)
        {
            _playerService = playerService;
            _player = player;
            _gameData = gameData;
            _playData = playData;
            _editorSettings = editorSettings;

            _disposables = new CompositeDisposable(4);
            
            _treeView = Root.Q<TreeView>("frame-hierarchy-tree");
            _treeSource = new List<TreeData>(playerSettings.MaxFrameInstances);
            _childrenRegistry = new Dictionary<int, (TreeData, List<TreeData>)>(playerSettings.MaxFrameInstances);
            _childrenPool = ObjectPoolFactory.CreateDefault(CreateList, GetList, null, null,
                playerSettings.MaxFrameInstances, playerSettings.MaxFrameInstances);
            
            _treeView.itemsChosen += OnItemsChosen; // selectedIndicesChanged
            _treeView.bindItem = OnBindItem;
            _treeView.unbindItem = OnUnbindItem;
            _treeView.SetRootItems(_treeSource);
            return;

            List<TreeViewItemData<string>> CreateList() => new();
            void GetList(List<TreeViewItemData<string>> value) => value.Clear();
        }

        private void OnBindItem(VisualElement element, int index)
        {
            var button = element.Q<Button>();
            var item = _treeView.GetItemDataForIndex<string>(index);
            button.text = item;
        }
        private void OnUnbindItem(VisualElement element, int index)
        {
            var button = element.Q<Button>();
            button.text = string.Empty;
        }
        private void OnItemsChosen(IEnumerable<object> objects)
        {
            
        }
        
        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _playerService.LevelSimulated.Subscribe(_ => UpdateFrame(true)).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        private void UpdateFrame(bool renderInframes) // render only frame hierarchy, inframe still debug objects
        {
            // TODO use renderInframes
            if (!_playData.levelInitialized) return;
            
            // Clear
            foreach (var kvp in _childrenRegistry)
                _childrenPool.Release(kvp.Value.Item2);
            _childrenRegistry.Clear();
            _treeSource.Clear();

            var instanceCount = _player.LevelFrameState.FrameIds.InstanceCount;
            var frameIds = _player.LevelFrameState.FrameIds.Ids;
            var instances = _gameData.LevelState.Instances.Instances;
            var parentMap = _gameData.LevelState.Ids.Id2ParentId;

            // TODO add camera here
            for (var i = 0; i < instanceCount; i++) // root pass
            {
                var objectId = frameIds[i];
                var instance = instances[objectId];
                var text = $"{instance.type.ToString()} - {objectId}";
                
                var children = _childrenPool.Get();
                var data = new TreeData(objectId, text, children);
                _childrenRegistry[objectId] = (data, children); // data for children pass
            }
            for (var i = 0; i < instanceCount; i++) // children pass
            {
                var objectId = frameIds[i];
                var (data, _) = _childrenRegistry[objectId];
                var parentId = parentMap[objectId];
                
                if (_childrenRegistry.TryGetValue(parentId, out var bind)) // parent is optional
                    bind.Item2.Add(data); // update data for parent children
                else _treeSource.Add(data); // otherwise it's a root element, core data for TreeView
            }
            _treeView.SetRootItems(_treeSource);
            _treeView.RefreshItems(); // TODO update only if changes, selection is resets itself
        }

        public struct Entry // TODO use it, also in future selection
        {
            public FrameHierarchyType Type;
            public int ObjectId;
            public ObjectType ObjectType;
            public string Name;

            public Entry(FrameHierarchyType type, int objectId, ObjectType objectType, string name)
            {
                Type = type;
                ObjectId = objectId;
                ObjectType = objectType;
                Name = name;
            }

            public Entry CreateObject(int objectId, ObjectType objectType, string objectName)
            {
                return new Entry(FrameHierarchyType.Object, objectId, objectType, objectName);
            }
            public Entry CreateInframe(int objectId, ObjectType objectType, string objectName)
            {
                return new Entry(FrameHierarchyType.Inframe, objectId, objectType, objectName);
            }
            public Entry CreateCamera(string cameraName)
            {
                return new Entry(FrameHierarchyType.Inframe, IdRules.CameraObjectId, default, cameraName);
            }
        }
    }
}