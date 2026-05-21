using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Core;
using Core.Extensions;
using Core.Models;
using Core.Utils;
using Cysharp.Threading.Tasks;
using Services.Menu.Utils;
using Services.Menu.ViewsUnmanaged;
using Services.Root;
using Services.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace Services.Menu.Views
{
    public class PlaylistsView : View, ITickable
    {
        private readonly GameData _gameData;
        private readonly MenuSettings _menuSettings;
        private readonly PlaylistsExplorer _playlistsExplorer;
        private readonly PlaylistsCache _playlistsCache;
        private CancellationTokenSource _playlistsTokenSource;

        private readonly Button _back;
        private readonly TextField _search;
        private readonly LoadingImageView _loadingImageView;
        private readonly ListView _listView;
        
        public PlaylistsView(GameData gameData, MenuSettings menuSettings, 
            PlaylistsExplorer playlistsExplorer, PlaylistsCache playlistsCache, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _menuSettings = menuSettings;
            _playlistsExplorer = playlistsExplorer;
            _playlistsCache = playlistsCache;
            _playlistsTokenSource = new CancellationTokenSource();

            _back = Root.Q<Button>("back");
            _search = Root.Q<TextField>("search");
            _loadingImageView = new LoadingImageView(root.Q("loading-image"));
            _listView = Root.Q<ListView>("content");
            _listView.makeItem = MakeItem;
            _listView.bindItem = BindItem;
            _listView.itemsSource = _playlistsCache.Infos;
            _listView.selectionType = SelectionType.Single;
            _listView.itemsChosen += ListViewOnItemsChosen;
        }
        
        private VisualElement MakeItem() => _menuSettings.LevelPreviewTemplate.Instantiate();
        private void BindItem(VisualElement element, int index)
        {
            var logo = element.Q<Image>("logo");
            var label = element.Q<Label>("label");
            var description = element.Q<Label>("description");

            var entry = _playlistsCache.Infos[index];
            logo.image = entry.Logo;
            label.text = entry.Meta.LevelName.ToStringItem();
            description.text = entry.Meta.LevelDescription.ToStringItem();
        }
        private void ListViewOnItemsChosen(IEnumerable<object> selectedItems)
        {
            var info = (LevelInfo)selectedItems.First(obj => obj is LevelInfo info && info.IsValid());
            _gameData.SetMeta(info);
            Manager.Show<LevelView>();
        }
        private void PlaylistsCacheOnEntriesUpdated()
        {
            _listView.RefreshItems();
        }
        
        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _back.RegisterCallback<ClickEvent>(Close);
            _search.RegisterValueChangedCallback(SearchTextChanged);
            _playlistsCache.EntriesUpdated += PlaylistsCacheOnEntriesUpdated;
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _back.UnregisterCallback<ClickEvent>(Close);
            _search.UnregisterValueChangedCallback(SearchTextChanged);
            _playlistsCache.EntriesUpdated -= PlaylistsCacheOnEntriesUpdated;
        }

        public void Tick()
        {
            _loadingImageView.Tick();
        }

        private static readonly InputAction CancelAction = InputSystem.actions.FindAction("Cancel");
        protected override void ShowImpl()
        {
            base.ShowImpl();
            CancelAction.performed += Close;
            
            _playlistsTokenSource = new CancellationTokenSource();
            try { _playlistsExplorer.Fetch(_playlistsTokenSource.Token).Forget(); }
            catch (OperationCanceledException) { }
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _loadingImageView.Hide();
            CancelAction.performed -= Close;
            
            _playlistsTokenSource.Cancel();
            _playlistsCache.Clear();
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