using System;
using BH.SDK.Models.Data;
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
    /// Modal browser over the device-wide Theme library (ThemeLibraryService, PersistentData/
    /// resources/themes/) - opened from LevelThemesView's "Import" button. A ListView bound directly
    /// to ThemeLibraryService.List (virtualized - only visible rows are ever bound, so this stays
    /// smooth for very large libraries) refreshed on every EntriesUpdated tick, which
    /// ThemeLibraryService.Fetch fires once per file as it loads - so entries appear one at a time
    /// while scanning instead of everything popping in at once after a long wait. Picking a row
    /// imports it into the current level (LevelThemesService.AddFromLibrary).
    /// </summary>
    public class ThemeLibraryBrowserView : View
    {
        private readonly ThemeLibraryService _library;
        private readonly LevelThemesService _themesService;
        private readonly GameData _gameData;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;

        private readonly ListView _list;
        private readonly Button _refresh;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly AsyncRunner _fetchRunner;
        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(8);
        private Action _onImported;

        public ThemeLibraryBrowserView(ThemeLibraryService library, LevelThemesService themesService, GameData gameData,
            EditorSettings editorSettings, UserLogger logger, VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _library = library;
            _themesService = themesService;
            _gameData = gameData;
            _editorSettings = editorSettings;
            _logger = logger;

            _fetchRunner = new AsyncRunner(_library.Fetch);

            _list = Root.Q<ListView>("theme-library-browser-list");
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
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);
            _library.EntriesUpdated.Subscribe(_ => _list.RefreshItems()).AddTo(_disposables);
            _fetchRunner.AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _disposables.Dispose();
        }
        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
            _fetchRunner.CallAsync();
        }
        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _fetchRunner.Cancel();
            _onImported = null;
        }

        /// <summary> Opens the browser, invoking onImported once a theme was successfully imported into the current level. </summary>
        public void Open(Action onImported)
        {
            _onImported = onImported;
            Show();
        }

        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.ThemeLibraryItem.Instantiate();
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
            var theme = _library.List[index];
            var name = string.IsNullOrEmpty(theme.Name) ? "(unnamed)" : theme.Name;
            element.Q<Label>("name").text = $"{name} ({theme.ThemeId.value})";

            var inLevel = _gameData.ValidLevel && _gameData.Level.Resources.Themes.ContainsKey(theme.ThemeId);
            element.Q<Label>("in-level").style.display = inLevel ? DisplayStyle.Flex : DisplayStyle.None;

            var state = (ItemState)element.userData;
            state.OnPick = () => Pick(theme.ThemeId);
            state.OnDelete = () => Delete(theme.ThemeId);
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
        private void Delete(ThemeId themeId)
        {
            _library.DeleteTheme(themeId);
        }
        private void Pick(ThemeId themeId)
        {
            try
            {
                _themesService.AddFromLibrary(themeId);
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
