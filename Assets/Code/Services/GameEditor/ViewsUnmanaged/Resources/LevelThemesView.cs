using System;
using System.Collections.Generic;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Lists the level's Themes. Standalone (pure authored data, no file/URI): Add/Edit hand off to
    /// ThemeEditorView, Remove goes through LevelThemesService.
    /// </summary>
    public class LevelThemesView : View
    {
        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly LevelThemesService _themesService;
        private readonly ThemeEditorView _editor;
        private readonly ThemeLibraryBrowserView _libraryBrowser;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;
        private readonly BusyGateService _busy;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.Themes is a Dictionary<ThemeId,Theme> (unordered, not IList) - ListView needs
        // an IList itemsSource, so this is a rebuilt-on-Refresh snapshot, same role as
        // LevelShapesView's direct list reference but materialized instead of aliased.
        private readonly List<ThemeData> _themes = new();

        private readonly CompositeDisposable _disposables = new(8);

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelThemesView(GameData gameData, LevelThemesService themesService,
            ThemeEditorView editor, ThemeLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, BusyGateService busy,
            ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _deleteConfirm = deleteConfirm;
            _busy = busy;
            _gameData = gameData;
            _themesService = themesService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;
            _text = text;

            _list = Root.Q<ListView>("resources-themes-list");
            _add = Root.Q<Button>("resources-themes-add");
            _import = Root.Q<Button>("resources-themes-import");

            _list.itemsSource = _themes;
            _list.makeItem = MakeItem;
            _list.bindItem = BindItem;
            _list.selectionType = SelectionType.None;
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();
            _add.SubscribeCallback<ClickEvent>(OnAddClicked).AddTo(_disposables);
            _import.SubscribeCallback<ClickEvent>(OnImportClicked).AddTo(_disposables);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN_COMPLETED.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            _themes.Clear();
            if (_gameData.ValidLevel)
                _themes.AddRange(_gameData.Level.Resources.Themes.Values);

            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // LevelShapesView - avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.LevelThemeItem.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnEdit?.Invoke());
            element.Q<Button>("export").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnExport?.Invoke();
            });
            element.Q<Button>("remove").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnRemove?.Invoke();
            });
            return element;
        }
        private sealed class ItemState
        {
            public Action OnEdit;
            public Action OnExport;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var theme = _themes[index];
            var name = string.IsNullOrEmpty(theme.Name) ? "(unnamed)" : theme.Name;
            element.Q<Label>("name").text = $"{name} ({theme.ThemeId.value})";

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.OpenExisting(theme.ThemeId, theme.Name, theme.Matrix, theme.ColorNames, Refresh);
            state.OnExport = () => ExportTheme(theme.ThemeId);
            // Asked only when something still points at it: ResourceDeleteConfirmView.
            state.OnRemove = () =>
            {
                var references = ResourceReferenceUtils.CountThemeReferences(_gameData.Level, theme.ThemeId);
                if (references <= 0)
                {
                    _themesService.RemoveTheme(theme.ThemeId);
                    Refresh();
                    return;
                }

                _deleteConfirm.Ask(references, () =>
                {
                    _themesService.RemoveTheme(theme.ThemeId);
                    Refresh();
                });
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // One export at a time: the library service tests for the file BEFORE writing, so two presses both
        // pass and write one path twice. Rows are pooled, so the busy slot is the whole guard.
        private async void ExportTheme(ThemeId themeId)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            try
            {
                await _themesService.ExportToLibrary(themeId);
                _logger.InfoKey("editor_themes_exported-library");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
