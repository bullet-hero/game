using System;
using System.Collections.Generic;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using BH.Services.GameEditor.ViewsUnmanaged;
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
    /// shape as LevelShapesView - no file/URI/browse/reimport concept, themes are pure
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

        private readonly AfterBeatFolderService _afterBeatFolders;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;
        private readonly Button _importAfterBeat;
        private readonly Button _exportAfterBeat;

        // Level.Resources.Themes is a Dictionary<ThemeId,Theme> (unordered, not IList) - ListView needs
        // an IList itemsSource, so this is a rebuilt-on-Refresh snapshot, same role as
        // LevelShapesView's direct list reference but materialized instead of aliased.
        private readonly InteropReportView _interopReport;

        private readonly List<ThemeData> _themes = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelThemesView(GameData gameData, LevelThemesService themesService,
            ThemeEditorView editor, ThemeLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, AfterBeatFolderService afterBeatFolders,
            InteropReportView interopReport, VisualElement root) : base(root)
        {
            _afterBeatFolders = afterBeatFolders;
            _interopReport = interopReport;
            _gameData = gameData;
            _themesService = themesService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-themes-list");
            _add = Root.Q<Button>("resources-themes-add");
            _import = Root.Q<Button>("resources-themes-import");
            _importAfterBeat = Root.Q<Button>("resources-themes-import-afterbeat");
            _exportAfterBeat = Root.Q<Button>("resources-themes-export-afterbeat");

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
            _importAfterBeat.SubscribeCallback<ClickEvent>(OnImportAfterBeatClicked).AddTo(_disposables);
            _exportAfterBeat.SubscribeCallback<ClickEvent>(OnExportAfterBeatClicked).AddTo(_disposables);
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
        // LevelShapesView - avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.LevelThemeItemTemplate.Instantiate();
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
            state.OnEdit = () => _editor.OpenExisting(theme.ThemeId, theme.Name, theme.Matrix, Refresh);
            state.OnExport = () => ExportTheme(theme.ThemeId);
            state.OnRemove = () =>
            {
                _themesService.RemoveTheme(theme.ThemeId);
                Refresh();
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // A .vgt is how Afterbeat shares one theme, outside any level. It lands as an ordinary
        // level theme here - the id is derived from the file's own, so importing the same file
        // twice updates rather than duplicates.
        private const string ThemeImportName = "Afterbeat theme import";
        private const string ThemeExportName = "Afterbeat theme export";

        private void OnImportAfterBeatClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var json = _afterBeatFolders.PickAndReadDocument("Select an Afterbeat theme (.vgt)", "vgt");
            if (string.IsNullOrEmpty(json)) return;

            var report = new InteropReport();
            var theme = AfterBeatInterop.ImportTheme(json, report);
            if (theme == null)
            {
                _logger.Error($"Could not read that .vgt. {report}");
                return;
            }

            _themesService.AddTheme(theme.Name, theme.Matrix);
            _logger.Info($"Imported Afterbeat theme '{theme.Name}'.");
            _interopReport.Open(report, ThemeImportName);
            Refresh();
        }

        // Every theme of the level at once, into a folder the author picks: Afterbeat keeps themes
        // in a library of its own, so one file each is the shape it expects.
        private void OnExportAfterBeatClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;
            if (_gameData.Level.Resources.Themes.Count == 0)
            {
                _logger.Warn("This level has no themes to export.");
                return;
            }

            var folder = _afterBeatFolders.PickFolder("Choose where to write the .vgt files");
            if (string.IsNullOrEmpty(folder)) return;

            var written = 0;
            var exportReport = new InteropReport();
            foreach (var pair in _gameData.Level.Resources.Themes)
            {
                var json = AfterBeatInterop.ExportTheme(pair.Value, exportReport);
                var name = SafeFileName(pair.Value.Name, pair.Key.value.ToString("N"));
                if (_afterBeatFolders.WriteDocument(folder, name + ".vgt", json)) written++;
            }

            _logger.Info($"Exported {written} theme(s) to '{folder}'. Afterbeat theme colours carry no alpha.");
            _interopReport.Open(exportReport, ThemeExportName);
        }

        // A theme's name is authored text and reaches a file name; anything a path cannot hold
        // becomes an underscore, and a nameless theme falls back to its id.
        private static string SafeFileName(string name, string fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;

            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (var character in name)
                builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
            return builder.ToString();
        }

        private async void ExportTheme(ThemeId themeId)
        {
            try
            {
                await _themesService.ExportToLibrary(themeId);
                _logger.Info("Theme exported to the device library.");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
