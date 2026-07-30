using System;
using BH.SDK.Models.Primitives;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Async;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Modal browser over the device-wide Collider library (ColliderLibraryService, PersistentData/
    /// resources/colliders/) - opened from LevelCollidersView's "Import" button. Same ListView-bound,
    /// incrementally-refreshed shape as ThemeLibraryBrowserView/EffectLibraryBrowserView (see those
    /// classes) - see ColliderLibraryService.List/EntriesUpdated. Picking a row imports it into the
    /// current level (LevelCollidersService.AddFromLibrary).
    /// </summary>
    public class ColliderLibraryBrowserView : View
    {
        private readonly ColliderLibraryService _library;
        private readonly LevelCollidersService _collidersService;
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;

        private readonly ListView _list;
        private readonly Button _refresh;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly AsyncRunner _fetchRunner;
        private readonly CompositeDisposable _disposables = new(8);
        private Action _onImported;

        public ColliderLibraryBrowserView(ColliderLibraryService library, LevelCollidersService collidersService, GameData gameData,
            EditorSettings editorSettings, UserLogger logger, VisualElement root) : base(root)
        {
            _library = library;
            _collidersService = collidersService;
            _gameData = gameData;
            _editorSettings = editorSettings;
            _logger = logger;

            _fetchRunner = new AsyncRunner(_library.Fetch);

            _list = Root.Q<ListView>("collider-library-browser-list");
            _refresh = Root.Q<Button>("refresh");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _list.itemsSource = _library.List;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _refresh.SubscribeCallback<ClickEvent>(_ => _fetchRunner.CallAsync()).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _library.EntriesUpdated.Subscribe(_ => _list.RefreshItems()).AddTo(_disposables);
            _fetchRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _fetchRunner.CallAsync();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _fetchRunner.Cancel();
            _onImported = null;
        }

        /// <summary> Opens the browser, invoking onImported once a collider was successfully imported into the current level. </summary>
        public void Open(Action onImported)
        {
            _onImported = onImported;
            Show();
        }

        private VisualElement MakeItem()
        {
            var element = _editorSettings.ColliderLibraryItemTemplate.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnPick?.Invoke());
            element.Q<Button>("delete").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnDelete?.Invoke();
            });
            return element;
        }
        private sealed class ItemState
        {
            public Action OnPick;
            public Action OnDelete;
        }
        private void BindItem(VisualElement element, int index)
        {
            var collider = _library.List[index];
            var name = string.IsNullOrEmpty(collider.ColliderName) ? "(unnamed)" : collider.ColliderName;
            element.Q<Label>("name").text = $"{name} ({collider.ColliderId.value}): {collider.Triangles.Count} triangles";

            var inLevel = _gameData.ValidLevel && _gameData.Level.Resources.CompositeShapes.ContainsKey(collider.ColliderId);
            element.Q<Label>("in-level").style.display = inLevel ? DisplayStyle.Flex : DisplayStyle.None;

            var state = (ItemState)element.userData;
            state.OnPick = () => Pick(collider.ColliderId);
            state.OnDelete = () => Delete(collider.ColliderId);
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Delete(ColliderId colliderId)
        {
            _library.DeleteCollider(colliderId);
        }
        private void Pick(ColliderId colliderId)
        {
            try
            {
                _collidersService.AddFromLibrary(colliderId);
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
                return;
            }

            var callback = _onImported;
            Hide();
            callback?.Invoke();
        }
    }
}
