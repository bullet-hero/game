using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.Core.Extensions;
using BH.Core.Models;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.UI;
using BH.Services.Shared.ViewsUnmanaged;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Menu.Views
{
    public class LevelsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly MenuSettings _menuSettings;
        private readonly LevelsExplorer _levelsExplorer;
        private readonly LevelsCache _levelsCache;

        private readonly Button _back;
        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;
        
        public LevelsView(GameData gameData, MenuSettings menuSettings, 
            LevelsExplorer levelsExplorer, LevelsCache levelsCache, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _menuSettings = menuSettings;
            _levelsExplorer = levelsExplorer;
            _levelsCache = levelsCache;
            _levelsTokenSource = new CancellationTokenSource();

            _back = Root.Q<Button>("back");
            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _listView = Root.Q<ListView>("content");
            
            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _levelsCache.List;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += ListViewOnItemsChosen;
        }
        
        private VisualElement MakeItem() => _menuSettings.LevelPreviewTemplate.Instantiate();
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
        private void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            var info = (LevelMetaInfo)selectedItems.First(obj => obj is LevelMetaInfo info && info.IsValid());
            _gameData.SetMeta(info);
            
            Manager.Show<LevelView>();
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
            _back.RegisterCallback<ClickEvent>(Close);
            _search.RegisterValueChangedCallback(SearchTextChanged);
            _levelsCache.EntriesUpdated += LevelsCacheOnEntriesUpdated;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _search.UnregisterValueChangedCallback(SearchTextChanged);
            _levelsCache.EntriesUpdated -= LevelsCacheOnEntriesUpdated;
        }

        public void Tick()
        {
            _loadingImageView.Tick();
        }

        private CancellationTokenSource _levelsTokenSource;
        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += Close;
            
            _levelsTokenSource = new CancellationTokenSource();
            try { _levelsExplorer.Fetch(_levelsTokenSource.Token).Forget(); }
            catch (OperationCanceledException) { }
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            CancelAction.performed -= Close;
            _loadingImageView.Hide();
            
            _levelsTokenSource.Cancel();
            _levelsCache.Clear(_gameData.MetaInfo);
        }
        
        private void Close(InputAction.CallbackContext ctx)
        {
            Manager.Back();
        }
        private void Close(ClickEvent e)
        {
            Manager.Back();
        }
        private void SearchTextChanged(ChangeEvent<string> e)
        {
            Debug.Log($"Search text: {e.newValue}");
        }
    }
}