using System;
using System.Collections.Generic;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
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

        private readonly ListView _list;
        private readonly TextField _newName;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.Prefabs is a Dictionary<PrefabId,Prefab> (unordered, not IList) - ListView
        // needs an IList itemsSource, same rebuilt-on-Refresh snapshot as LevelThemesView._themes.
        private readonly List<Prefab> _prefabs = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelPrefabsView(GameData gameData, LevelPrefabsService prefabsService,
            PrefabLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _prefabsService = prefabsService;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-prefabs-list");
            _newName = Root.Q<TextField>("resources-prefabs-name");
            _add = Root.Q<Button>("resources-prefabs-add");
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
            public Action<string> OnExport;
            public Action OnRemove;
        }
        private void BindItem(VisualElement element, int index)
        {
            var prefab = _prefabs[index];
            var name = string.IsNullOrEmpty(prefab.Name) ? "(unnamed)" : prefab.Name;
            element.Q<Label>("name").text = $"{name} ({prefab.Objects.Count} objects)";

            var state = (ItemState)element.userData;
            state.OnExport = format => ExportPrefab(prefab.PrefabId, format);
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

        private async void ExportPrefab(PrefabId prefabId, string formatValue)
        {
            var format = formatValue == "Bson" ? SerializationType.Bson : SerializationType.Json;
            try
            {
                await _prefabsService.ExportToLibrary(prefabId, format);
                _logger.Info("Prefab exported to the device library.");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
