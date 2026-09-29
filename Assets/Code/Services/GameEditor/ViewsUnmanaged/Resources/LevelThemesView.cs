using System;
using System.Collections.Generic;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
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
    /// Lists the current level's Themes (Level.Resources.Themes / LevelState.Themes.Matrices). Same
    /// shape as LevelShapesView - no file/URI/browse/reimport concept, themes are pure
    /// in-editor-authored data - so this is a standalone View; Add/Edit both hand off to
    /// ThemeEditorView, Remove goes straight through LevelThemesService.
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

        private readonly ABFolderService _afterBeatFolders;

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

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelThemesView(GameData gameData, LevelThemesService themesService,
            ThemeEditorView editor, ThemeLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, ABFolderService afterBeatFolders,
            InteropReportView interopReport, BusyGateService busy,
            ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _deleteConfirm = deleteConfirm;
            _busy = busy;
            _afterBeatFolders = afterBeatFolders;
            _interopReport = interopReport;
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
            _importAfterBeat.SubscribeCallback<ClickEvent>(OnImportABClicked).AddTo(_disposables);
            _exportAfterBeat.SubscribeCallback<ClickEvent>(OnExportABClicked).AddTo(_disposables);

            // Neither button exists where the interop cannot run - see Utils/ABInteropSurface.
            ABInteropSurface.Gate(_afterBeatFolders.IsSupported, _importAfterBeat, _exportAfterBeat);
        }
        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }
        // A tab: ButtonMaskGroupWrapper hides it whenever another one is picked, so it leaves the
        // panel while unselected, and anything it schedules waits for the next show.
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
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
            // ASKED ONLY WHEN SOMETHING STILL POINTS AT IT - a resource nothing references is
            // deleted straight through, since a confirmation that always appears is one an
            // author learns to dismiss without reading. ResourceDeleteConfirmView's own header
            // carries why this is not the app-wide DangerousActionView.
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

        // A .vgt is how Afterbeat shares one theme, outside any level. It lands as an ordinary
        // level theme here - the id is derived from the file's own, so importing the same file
        // twice updates rather than duplicates.
        private const string ThemeImportName = "Afterbeat theme import";
        private const string ThemeExportName = "Afterbeat theme export";

        private async void OnImportABClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var json = await _afterBeatFolders.PickAndReadDocumentAsync(_text.Get("editor_interop_pick-theme"), "vgt");
            if (string.IsNullOrEmpty(json)) return;

            var report = new InteropReport();
            var theme = ABInterop.ImportTheme(json, report);
            if (theme == null)
            {
                _logger.ErrorKey("editor_themes_vgt-unreadable", report);
                return;
            }

            _themesService.AddTheme(theme.Name, theme.Matrix);
            _logger.InfoKey("editor_themes_imported", theme.Name);
            _interopReport.Open(report, ThemeImportName);
            Refresh();
        }

        // Every theme of the level at once, into a folder the author picks: Afterbeat keeps themes
        // in a library of its own, so one file each is the shape it expects.
        private async void OnExportABClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;
            if (_gameData.Level.Resources.Themes.Count == 0)
            {
                _logger.WarnKey("editor_themes_none-to-export");
                return;
            }

            var folder = await _afterBeatFolders.PickFolderAsync(_text.Get("editor_interop_write-themes"));
            if (string.IsNullOrEmpty(folder)) return;

            var written = 0;
            var exportReport = new InteropReport();
            foreach (var pair in _gameData.Level.Resources.Themes)
            {
                var json = ABInterop.ExportTheme(pair.Value, exportReport);
                var name = SafeFileName(pair.Value.Name, pair.Key.value.ToString("N"));
                if (_afterBeatFolders.WriteDocument(folder, name + ".vgt", json)) written++;
            }

            _logger.InfoKey("editor_themes_exported-folder", written, folder);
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

        // ONE EXPORT AT A TIME. The library service refuses to overwrite by testing for the
        // file BEFORE writing it, so two presses both pass that test while the first write is
        // still in flight - two concurrent writes to one path, and the entry added to the
        // library list twice. The row button is pooled and rebound, so the busy slot is the
        // whole guard here; there is no fixed button to grey.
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
