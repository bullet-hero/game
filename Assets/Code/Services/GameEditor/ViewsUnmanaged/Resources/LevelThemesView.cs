using System;
using System.Collections.Generic;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Lists the current level's Themes (Level.Resources.Themes / LevelState.Themes.Matrices). Same
    /// shape as LevelCollidersView - no file/URI/browse/reimport concept, themes are pure
    /// in-editor-authored data - so this is a standalone View; Add/Edit both hand off to
    /// ThemeEditorView, Remove goes straight through LevelThemesService.
    /// </summary>
    public class LevelThemesView : View
    {
        private readonly GameData _gameData;
        private readonly LevelThemesService _themesService;
        private readonly ThemeEditorView _editor;
        private readonly ThemeLibraryBrowserView _libraryBrowser;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.Themes is a Dictionary<ThemeId,Theme> (unordered, not IList) - ListView needs
        // an IList itemsSource, so this is a rebuilt-on-Refresh snapshot, same role as
        // LevelCollidersView's direct list reference but materialized instead of aliased.
        private readonly List<ThemeData> _themes = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelThemesView(GameData gameData, LevelThemesService themesService,
            ThemeEditorView editor, ThemeLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _themesService = themesService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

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
        // LevelCollidersView - avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.LevelThemeItemTemplate.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.RegisterCallback<ClickEvent>(_ => state.OnEdit?.Invoke());
            var exportFormat = element.Q<DropdownField>("export-format");
            element.Q<Button>("export").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnExport?.Invoke(exportFormat.value);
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
            public Action<string> OnExport;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var theme = _themes[index];
            var name = string.IsNullOrEmpty(theme.Name) ? "(unnamed)" : theme.Name;
            element.Q<Label>("name").text = $"{name} ({theme.ThemeId.value})";

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.OpenExisting(theme.ThemeId, theme.Name, theme.Matrix, Refresh);
            state.OnExport = format => ExportTheme(theme.ThemeId, format);
            state.OnRemove = () =>
            {
                _themesService.RemoveTheme(theme.ThemeId);
                Refresh();
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        private async void ExportTheme(ThemeId themeId, string formatValue)
        {
            var format = formatValue == "Bson" ? SerializationType.Bson : SerializationType.Json;
            try
            {
                await _themesService.ExportToLibrary(themeId, format);
                _logger.Info("Theme exported to the device library.");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
