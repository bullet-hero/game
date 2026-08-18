using System;
using System.Collections.Generic;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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
    /// Lists the current level's Prefabs (Level.Resources.Prefabs). Same shape as LevelThemesView,
    /// except there is no Tier B editor view - a Prefab's content (Objects/ObjectIdCounter) is
    /// edited through Prefab Mode (opened from a placed instance, see InspectorPrefabView), not
    /// from this list. Creating a new (empty) Prefab needs a name up front, unlike Theme/Effect/
    /// Collider whose "Create" hands off to their own editor for that - so this row has its own
    /// name TextField next to the Create button.
    /// </summary>
    public class LevelPrefabsView : View
    {
        private readonly GameData _gameData;
        private readonly LevelPrefabsService _prefabsService;
        private readonly PrefabLibraryBrowserView _libraryBrowser;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;

        private readonly AfterBeatFolderService _afterBeatFolders;
        private readonly InteropReportView _interopReport;

        private readonly ListView _list;
        private readonly TextField _newName;
        private readonly Button _add;
        private readonly Button _import;
        private readonly Button _importAfterBeat;
        private readonly Button _exportAfterBeat;

        // Level.Resources.Prefabs is a Dictionary<PrefabId,Prefab> (unordered, not IList) - ListView
        // needs an IList itemsSource, same rebuilt-on-Refresh snapshot as LevelThemesView._themes.
        private readonly List<Prefab> _prefabs = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelPrefabsView(GameData gameData, LevelPrefabsService prefabsService,
            PrefabLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, AfterBeatFolderService afterBeatFolders,
            InteropReportView interopReport, VisualElement root) : base(root)
        {
            _afterBeatFolders = afterBeatFolders;
            _interopReport = interopReport;
            _gameData = gameData;
            _prefabsService = prefabsService;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-prefabs-list");
            _newName = Root.Q<TextField>("resources-prefabs-name");
            _add = Root.Q<Button>("resources-prefabs-add");
            _import = Root.Q<Button>("resources-prefabs-import");
            _importAfterBeat = Root.Q<Button>("resources-prefabs-import-afterbeat");
            _exportAfterBeat = Root.Q<Button>("resources-prefabs-export-afterbeat");

            _list.itemsSource = _prefabs;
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
            _prefabs.Clear();
            if (_gameData.ValidLevel)
                _prefabs.AddRange(_gameData.Level.Resources.Prefabs.Values);

            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // LevelThemesView - avoids stacking click handlers on pooled/reused rows.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.LevelPrefabItemTemplate.Instantiate();
            var state = new ItemState();
            element.userData = state;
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
            public Action OnExport;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var prefab = _prefabs[index];
            var name = string.IsNullOrEmpty(prefab.Name) ? "(unnamed)" : prefab.Name;
            element.Q<Label>("name").text = $"{name} ({prefab.Objects.Count} objects)";

            var state = (ItemState)element.userData;
            state.OnExport = () => ExportPrefab(prefab.PrefabId);
            state.OnRemove = () =>
            {
                _prefabsService.RemovePrefab(prefab.PrefabId);
                Refresh();
            };
        }

        private void OnAddClicked(ClickEvent evt)
        {
            _prefabsService.AddPrefab(_newName.value);
            _newName.value = string.Empty;
            Refresh();
        }
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // A .vgp is one prefab shared outside a level. Shapes it needs that this game has no preset
        // for are synthesized into the LEVEL's own shape resources, which is what keeps the prefab
        // working once it is placed.
        private const string PrefabImportName = "Afterbeat prefab import";
        private const string PrefabExportName = "Afterbeat prefab export";

        private void OnImportAfterBeatClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var json = _afterBeatFolders.PickAndReadDocument("Select an Afterbeat prefab (.vgp)", "vgp");
            if (string.IsNullOrEmpty(json)) return;

            var report = new InteropReport();
            var options = new AfterBeatOptions(_gameData.Level.Settings.Framerate);
            var referenceTheme = FirstTheme();

            var prefab = AfterBeatInterop.ImportPrefab(json, options, report,
                _gameData.Level.Resources.CompositeShapes, referenceTheme);

            if (prefab == null)
            {
                _logger.Error($"Could not read that .vgp. {report}");
                return;
            }

            try
            {
                _prefabsService.AddPrefab(prefab);
            }
            catch (InvalidOperationException exception)
            {
                _logger.Error(exception.Message);
                return;
            }

            _logger.Info($"Imported Afterbeat prefab '{prefab.Name}' ({prefab.Objects.Count} object(s)).");
            foreach (var issue in report.Issues) _logger.Warn(issue.ToString());
            Refresh();
        }

        // Every prefab of the level at once, into a folder the author picks - Afterbeat keeps
        // prefabs in a library of its own, one file each.
        private void OnExportAfterBeatClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;
            if (_gameData.Level.Resources.Prefabs.Count == 0)
            {
                _logger.Warn("This level has no prefabs to export.");
                return;
            }

            var folder = _afterBeatFolders.PickFolder("Choose where to write the .vgp files");
            if (string.IsNullOrEmpty(folder)) return;

            var report = new InteropReport();
            var options = new AfterBeatOptions(_gameData.Level.Settings.Framerate);
            var referenceTheme = FirstTheme();
            var written = 0;

            foreach (var pair in _gameData.Level.Resources.Prefabs)
            {
                var json = AfterBeatInterop.ExportPrefab(pair.Value, options, report, referenceTheme);
                var name = SafeFileName(pair.Value.Name, pair.Key.value.ToString("N"));
                if (_afterBeatFolders.WriteDocument(folder, name + ".vgp", json)) written++;
            }

            _logger.Info($"{InteropTextService.Summary(report, PrefabExportName)} Wrote {written} file(s) to '{folder}'.");
            _interopReport.Open(report, PrefabExportName);
        }

        // Literal colours are matched against a theme, and a level's first one is the only answer
        // an author can predict - the active theme changes over time and a file does not.
        private BH.SDK.Models.Data.ThemeData FirstTheme()
        {
            foreach (var pair in _gameData.Level.Resources.Themes) return pair.Value;
            return null;
        }

        private static string SafeFileName(string name, string fallback)
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;

            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var builder = new System.Text.StringBuilder(name.Length);
            foreach (var character in name)
                builder.Append(Array.IndexOf(invalid, character) >= 0 ? '_' : character);
            return builder.ToString();
        }

        private async void ExportPrefab(PrefabId prefabId)
        {
            try
            {
                await _prefabsService.ExportToLibrary(prefabId);
                _logger.Info("Prefab exported to the device library.");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
