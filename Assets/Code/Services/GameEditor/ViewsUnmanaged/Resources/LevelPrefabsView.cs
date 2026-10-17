using System;
using System.Collections.Generic;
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
    /// Lists the level's Prefabs. As LevelThemesView, but with no editor view: content is edited in Prefab
    /// Mode (each row's Edit). Create needs a name up front, so the row has its own name TextField.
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

        private readonly ListView _list;
        private readonly TextField _newName;
        private readonly Button _add;
        private readonly Button _pack;
        private readonly Button _import;

        // Level.Resources.Prefabs is a Dictionary<PrefabId,Prefab> (unordered, not IList) - ListView
        // needs an IList itemsSource, same rebuilt-on-Refresh snapshot as LevelThemesView._themes.
        private readonly List<Prefab> _prefabs = new();

        private readonly CompositeDisposable _disposables = new(8);

        // Entering Prefab Mode is this view's business; LEAVING the screen is not (a full-screen overlay):
        // the request goes up to LevelSettingsView, which hides itself, like OnOpenGeneratorRequested.
        private readonly Subject<Unit> _editRequested = new();
        public IObservable<Unit> EditRequested => _editRequested;

        // PrefabModeService is resolved on demand to break a CYCLE: it takes EditorPanelsService, which holds
        // LevelSettingsView, which holds this view, and VContainer refuses to build the scope. RawEditService
        // reads GameData.ActivePrefabId for the same reason.
        private readonly IObjectResolver _resolver;
        private PrefabModeService _prefabModeCache;
        private PrefabModeService PrefabMode => _prefabModeCache ??= _resolver.Resolve<PrefabModeService>();

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelPrefabsView(GameData gameData, LevelPrefabsService prefabsService,
            IObjectResolver resolver,
            PrefabLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, PrefabPackService prefabPack, BusyGateService busy,
            ResourceDeleteConfirmView deleteConfirm, ILocalizedText text,
            VisualElement root) : base(root)
        {
            _deleteConfirm = deleteConfirm;
            _busy = busy;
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
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
            _editRequested.Dispose();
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
            // Asked only when something still points at it: ResourceDeleteConfirmView.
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

            // Disabled rather than hidden while a session is open, as InspectorPrefabView's "Edit Prefab":
            // nested Prefab Mode is refused (CanEnter), and a lost button reads as an unopenable prefab.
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

        // One export at a time: the library service tests for the file BEFORE writing, so two presses both
        // pass and write one path twice. Rows are pooled, so the busy slot is the whole guard.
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