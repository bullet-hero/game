using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class EditorLevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly ViewManager _manager;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly LevelsCache _levelsCache;
        private readonly EditorService _editorService;

        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;
        
        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            VisualElement root) : base(root)
        {
            _gameData = gameData;
            _editorSettings = editorSettings;
            _manager = manager;
            _levelsExplorer = levelsExplorer;
            _levelsCache = levelsCache;
            _editorService = editorService;
            _levelsTokenSource = new CancellationTokenSource();

            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _listView = Root.Q<ListView>("content");
            
            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _levelsCache.List;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += ListViewOnItemsChosen;
        }
        
        private VisualElement MakeItem() => _editorSettings.LevelPreviewTemplate.Instantiate();
        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("logo");
            var label = element.Q<Label>("label");
            var description = element.Q<Label>("description");

            var info = _levelsCache.List[index];
            logo.image = info.Logo;
            label.text = info.Meta.LevelName.ToStringItem();
            description.text = info.Meta.LevelDescription.ToStringItem();
        }
        private CancellationTokenSource _loadLevelTokenSource = new();
        private async void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            _loadLevelTokenSource.Cancel();
            _loadLevelTokenSource = new CancellationTokenSource();
            try
            {
                var info = (LevelMetaInfo)selectedItems.First(obj => obj is LevelMetaInfo info && info.IsValid());
                await _editorService.LoadLevelAsync(info, _loadLevelTokenSource.Token);
                _manager.Hide<EditorSettingsView>();
            }
            catch (OperationCanceledException) { }
        }
        private void LevelsCacheOnEntriesUpdated()
        {
            if (_levelsCache.List.Count == 0)
                _loadingImageView.Show();
            else _loadingImageView.Hide();
            
            _listView.RefreshItems();
        }
        
        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _search.RegisterValueChangedCallback(SearchTextChanged);
            _levelsCache.EntriesUpdated += LevelsCacheOnEntriesUpdated;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _search.UnregisterValueChangedCallback(SearchTextChanged);
            _levelsCache.EntriesUpdated -= LevelsCacheOnEntriesUpdated;
        }

        public void Tick()
        {
            if (IsVisible) 
                _loadingImageView.Tick();
        }

        private CancellationTokenSource _levelsTokenSource;
        protected override void ShowImpl()
        {
            base.ShowImpl();
            
            _levelsTokenSource = new CancellationTokenSource();
            try { _levelsExplorer.Fetch(_levelsTokenSource.Token).Forget(); }
            catch (OperationCanceledException) { }
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            
            _levelsTokenSource.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
        
        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
        }
    }
}