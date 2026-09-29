using System;
using System.Collections.Generic;
using BH.SDK.Interop;
using BH.SDK.Interop.AfterBeat;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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
using VContainer;
using BH.Shared.Localization;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Lists the current level's Prefabs (Level.Resources.Prefabs). Same shape as LevelThemesView,
    /// except there is no Tier B editor view - a Prefab's content (Objects/ObjectIdCounter) is
    /// edited through Prefab Mode, which each row's own "Edit" button opens directly on that
    /// template. Creating a new (empty) Prefab needs a name up front, unlike Theme/Effect/
    /// Collider whose "Create" hands off to their own editor for that - so this row has its own
    /// name TextField next to the Create button.
    /// </summary>
    public class LevelPrefabsView : View
    {
        private readonly GameData _gameData;
        private readonly ILocalizedText _text;
        private readonly LevelPrefabsService _prefabsService;
        private readonly PrefabLibraryBrowserView _libraryBrowser;
        private readonly PrefabPackService _prefabPack;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;
        private readonly BusyGateService _busy;

        private readonly ABFolderService _afterBeatFolders;
        private readonly InteropReportView _interopReport;

        private readonly ListView _list;
        private readonly TextField _newName;
        private readonly Button _add;
        private readonly Button _pack;
        private readonly Button _import;
        private readonly Button _importAfterBeat;
        private readonly Button _exportAfterBeat;

        // Level.Resources.Prefabs is a Dictionary<PrefabId,Prefab> (unordered, not IList) - ListView
        // needs an IList itemsSource, same rebuilt-on-Refresh snapshot as LevelThemesView._themes.
        private readonly List<Prefab> _prefabs = new();

        private readonly CompositeDisposable _disposables = new(8);

        // Entering Prefab Mode is this view's own business, but LEAVING this screen is not: it is a
        // full-screen overlay drawn over the editor it would return the author to, so the request
        // travels up to LevelSettingsView, which hides itself - exactly the shape its own
        // OnOpenGeneratorRequested already has, and for the same reason.
        private readonly Subject<Unit> _editRequested = new();
        public IObservable<Unit> EditRequested => _editRequested;

        // PrefabModeService is resolved on demand rather than constructor-injected, and that is a
        // CYCLE BREAK rather than a style choice: it takes EditorPanelsService, which holds
        // LevelSettingsView, which holds this view - taking it here closes the loop and VContainer
        // refuses to build the scope at all. Same reason RawEditService reads GameData.ActivePrefabId
        // instead of asking this service, and the same call SearchNavigationService makes for
        // LevelSettingsView. By the time a row's button can be pressed the scope is long since up.
        private readonly IObjectResolver _resolver;
        private PrefabModeService _prefabModeCache;
        private PrefabModeService PrefabMode => _prefabModeCache ??= _resolver.Resolve<PrefabModeService>();

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelPrefabsView(GameData gameData, LevelPrefabsService prefabsService,
            IObjectResolver resolver,
            PrefabLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, ABFolderService afterBeatFolders, PrefabPackService prefabPack,
            InteropReportView interopReport, BusyGateService busy,
            ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _busy = busy;
            _afterBeatFolders = afterBeatFolders;
            _interopReport = interopReport;
            _gameData = gameData;
            _prefabsService = prefabsService;
            _resolver = resolver;
            _libraryBrowser = libraryBrowser;
            _prefabPack = prefabPack;
            _editorSettings = editorSettings;
            _logger = logger;
            _text = text;

            _list = Root.Q<ListView>("resources-prefabs-list");
            _newName = Root.Q<TextField>("resources-prefabs-name");
            _add = Root.Q<Button>("resources-prefabs-add");
            _pack = Root.Q<Button>("resources-prefabs-pack");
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
            _pack.SubscribeCallback<ClickEvent>(OnPackClicked).AddTo(_disposables);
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
            _editRequested.Dispose();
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
            _prefabs.Clear();
            if (_gameData.ValidLevel)
                _prefabs.AddRange(_gameData.Level.Resources.Prefabs.Values);

            _list.RefreshItems();
            // This screen covers the viewport, so the selection it packs is the one the author left
            // behind in it - greyed rather than absent, since a button that appears and disappears
            // with a selection nobody can see from here reads as a bug.
            _pack.SetEnabled(_prefabPack.HasPackableSelection);
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // LevelThemesView - avoids stacking click handlers on pooled/reused rows.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.LevelPrefabItem.Instantiate();
            var state = new ItemState();
            element.userData = state;
            element.Q<Button>("edit").RegisterCallback<ClickEvent>(evt =>
            {
                evt.StopPropagation();
                state.OnEdit?.Invoke();
            });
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
            var prefab = _prefabs[index];
            var name = string.IsNullOrEmpty(prefab.Root.Name) ? "(unnamed)" : prefab.Root.Name;
            element.Q<Label>("name").text = _text.Get("editor_prefabs_row", name,
                prefab.Objects.Count);

            var state = (ItemState)element.userData;
            state.OnEdit = () => EditPrefab(prefab.PrefabId);
            state.OnExport = () => ExportPrefab(prefab.PrefabId);
            // ASKED ONLY WHEN SOMETHING STILL POINTS AT IT - a resource nothing references is
            // deleted straight through, since a confirmation that always appears is one an
            // author learns to dismiss without reading. ResourceDeleteConfirmView's own header
            // carries why this is not the app-wide DangerousActionView.
            state.OnRemove = () =>
            {
                var references = ResourceReferenceUtils.CountPrefabReferences(_gameData.Level, prefab.PrefabId);
                if (references <= 0)
                {
                    _prefabsService.RemovePrefab(prefab.PrefabId);
                    Refresh();
                    return;
                }

                _deleteConfirm.Ask(references, () =>
                {
                    _prefabsService.RemovePrefab(prefab.PrefabId);
                    Refresh();
                });
            };

            // Disabled rather than hidden while a session is already open, the same call
            // InspectorPrefabView's own "Edit Prefab" makes: nested Prefab Mode is what
            // PrefabModeService.CanEnter refuses, and a row that loses its button reads as the
            // prefab having become unopenable.
            element.Q<Button>("edit").SetEnabled(PrefabMode.CanEnter(prefab.PrefabId));
        }

        // The screen closes itself (see EditRequested) - Prefab Mode's own timeline and inspector
        // tabs live in EditorView, which this screen covers completely.
        private void EditPrefab(PrefabId prefabId)
        {
            if (!PrefabMode.CanEnter(prefabId)) return;

            PrefabMode.EnterPrefabMode(prefabId);
            _editRequested.OnNext(Unit.Default);
        }

        private void OnAddClicked(ClickEvent evt)
        {
            _prefabsService.AddPrefab(_newName.value);
            _newName.value = string.Empty;
            Refresh();
        }

        // The name field is deliberately ignored: a pack names the template after the object it was
        // made from, and PrefabPackService is the one place that decides so - the row's own Create
        // button is what the field belongs to. Renaming afterwards is what this list already does.
        private void OnPackClicked(ClickEvent evt)
        {
            _prefabPack.PackSelection();
            Refresh();
        }

        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // A .vgp is one prefab shared outside a level. Shapes it needs that this game has no preset
        // for are synthesized into the LEVEL's own shape resources, which is what keeps the prefab
        // working once it is placed.
        private const string PrefabImportName = "Afterbeat prefab import";
        private const string PrefabExportName = "Afterbeat prefab export";

        private async void OnImportABClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;

            var json = await _afterBeatFolders.PickAndReadDocumentAsync(_text.Get("editor_interop_pick-prefab"), "vgp");
            if (string.IsNullOrEmpty(json)) return;

            var report = new InteropReport();
            var options = new ABOptions(_gameData.Level.Settings.Fps);
            var referenceTheme = FirstTheme();

            var prefab = ABInterop.ImportPrefab(json, options, report,
                _gameData.Level.Resources.CompositeShapes, referenceTheme);

            if (prefab == null)
            {
                _logger.ErrorKey("editor_prefabs_vgp-unreadable", report);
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

            _logger.InfoKey("editor_prefabs_imported", prefab.Root.Name, prefab.Objects.Count);
            foreach (var issue in report.Issues) _logger.Warn(issue.ToString());
            Refresh();
        }

        // Every prefab of the level at once, into a folder the author picks - Afterbeat keeps
        // prefabs in a library of its own, one file each.
        private async void OnExportABClicked(ClickEvent evt)
        {
            if (!_gameData.ValidLevel) return;
            if (_gameData.Level.Resources.Prefabs.Count == 0)
            {
                _logger.WarnKey("editor_prefabs_none-to-export");
                return;
            }

            var folder = await _afterBeatFolders.PickFolderAsync(_text.Get("editor_interop_write-prefabs"));
            if (string.IsNullOrEmpty(folder)) return;

            var report = new InteropReport();
            var options = new ABOptions(_gameData.Level.Settings.Fps);
            var referenceTheme = FirstTheme();
            var written = 0;

            foreach (var pair in _gameData.Level.Resources.Prefabs)
            {
                var json = ABInterop.ExportPrefab(pair.Value, options, report, referenceTheme);
                var name = SafeFileName(pair.Value.Root.Name, pair.Key.value.ToString("N"));
                if (_afterBeatFolders.WriteDocument(folder, name + ".vgp", json)) written++;
            }

            _logger.Info(
                $"{InteropTextService.Summary(report, PrefabExportName)} Wrote {written} file(s) to '{folder}'.");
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

        // ONE EXPORT AT A TIME. The library service refuses to overwrite by testing for the
        // file BEFORE writing it, so two presses both pass that test while the first write is
        // still in flight - two concurrent writes to one path, and the entry added to the
        // library list twice. The row button is pooled and rebound, so the busy slot is the
        // whole guard here; there is no fixed button to grey.
        private async void ExportPrefab(PrefabId prefabId)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            try
            {
                await _prefabsService.ExportToLibrary(prefabId);
                _logger.InfoKey("editor_prefabs_exported-library");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}