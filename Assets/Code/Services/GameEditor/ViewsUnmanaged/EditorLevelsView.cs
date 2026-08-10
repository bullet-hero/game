using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Core.Services;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Async;
using BH.Shared.Extensions;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.GameEditor.ViewsUnmanaged
{
    public class EditorLevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly LocalizationService _localization;
        private readonly EditorSettings _editorSettings;
        private readonly ViewManager _manager;
        private readonly LevelsCache _levelsCache;
        private readonly EditorService _editorService;
        
        private readonly AsyncRunner _levelsExplorerFetchRunner;
        private readonly AsyncRunner<LevelMetaInfo> _loadLevelRunner;

        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;

        private readonly CompositeDisposable _disposables;
        
        public EditorLevelsView(GameData gameData, EditorSettings editorSettings, ViewManager manager,
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, EditorService editorService,
            LocalizationService localization, VisualElement root) : base(root)
        {
            _localization = localization;
            _gameData = gameData;
            _editorSettings = editorSettings;
            _manager = manager;
            _levelsCache = levelsCache;
            _editorService = editorService;

            _levelsExplorerFetchRunner = new AsyncRunner(levelsExplorer.Fetch);
            _loadLevelRunner = new AsyncRunner<LevelMetaInfo>(LoadLevel);

            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _listView = Root.Q<ListView>("content");
            
            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _levelsCache.List;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += ListViewOnItemsChosen;

            _disposables = new CompositeDisposable(4);
        }
        
        private VisualElement MakeItem() => _editorSettings.LevelPreviewTemplate.Instantiate();
        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("logo");
            var label = element.Q<Label>("label");
            var description = element.Q<Label>("description");

            var info = _levelsCache.List[index];
            logo.image = info.Logo;
            label.text = _localization.Resolve(info.Meta.LevelName);
            description.text = _localization.Resolve(info.Meta.LevelDescription);
        }
        private void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            var item = selectedItems.FirstOrDefault(obj => obj is LevelMetaInfo info && info.IsValid());
            if (item == null) return;
            
            var info = (LevelMetaInfo)item;
            _loadLevelRunner.CallAsync(info);
        }
        private async UniTask LoadLevel(LevelMetaInfo info, CancellationToken token)
        {
            await _editorService.LoadLevelAsync(info, token);
            _manager.Hide<EditorSettingsView>();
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
            _search.SubscribeCallbackValue(SearchTextChanged).AddTo(_disposables);
            _levelsCache.EntriesUpdated.Subscribe(_ => LevelsCacheOnEntriesUpdated()).AddTo(_disposables);
            
            _levelsExplorerFetchRunner.AddTo(_disposables);
            _loadLevelRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        public void Tick()
        {
            if (IsVisible) 
                _loadingImageView.Tick();
        }

        protected override void ShowImpl()
        {
            base.ShowImpl();
            
            _levelsExplorerFetchRunner.CallAsync();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            _levelsExplorerFetchRunner.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
        
        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
        }
    }
}