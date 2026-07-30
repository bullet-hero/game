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
    /// Lists the current level's CompositeColliders. Doesn't fit BaseLevelResourceView (no
    /// file/URI/browse/reimport concept — colliders are pure in-editor-authored data) so it's a
    /// standalone View; Add/Edit both hand off to CompositeColliderEditorView, Remove goes
    /// straight through LevelCollidersService. Import/Export bridge to the device-wide
    /// ColliderLibraryService via ColliderLibraryBrowserView, same shape as LevelThemesView/
    /// LevelEffectsView.
    /// </summary>
    public class LevelCollidersView : View
    {
        private readonly GameData _gameData;
        private readonly LevelCollidersService _collidersService;
        private readonly CompositeColliderEditorView _editor;
        private readonly ColliderLibraryBrowserView _libraryBrowser;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.CompositeShapes is a Dictionary<ColliderId,CompositeCollider> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // Refresh() and read positionally in BindItem - same approach as LevelThemesView.
        private readonly List<CompositeCollider> _colliders = new();

        private readonly CompositeDisposable _disposables = new(8);

        public LevelCollidersView(GameData gameData, LevelCollidersService collidersService,
            CompositeColliderEditorView editor, ColliderLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, VisualElement root) : base(root)
        {
            _gameData = gameData;
            _collidersService = collidersService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-colliders-list");
            _add = Root.Q<Button>("resources-colliders-add");
            _import = Root.Q<Button>("resources-colliders-import");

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
            if (!_gameData.ValidLevel) return;
            _colliders.Clear();
            _colliders.AddRange(_gameData.Level.Resources.CompositeShapes.Values);
            _list.itemsSource = _colliders;
            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // BaseLevelResourceView — avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.LevelColliderItemTemplate.Instantiate();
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
            var collider = _colliders[index];
            var name = string.IsNullOrEmpty(collider.ColliderName) ? "(unnamed)" : collider.ColliderName;
            element.Q<Label>("name").text = $"{name} ({collider.ColliderId.value}): {collider.Triangles.Count} triangles";

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.OpenExisting(collider.ColliderId, collider.ColliderName, collider.Triangles, Refresh);
            state.OnExport = format => ExportCollider(collider.ColliderId, format);
            state.OnRemove = () =>
            {
                _collidersService.RemoveCollider(collider.ColliderId);
                Refresh();
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        private async void ExportCollider(ColliderId colliderId, string formatValue)
        {
            var format = formatValue == "Bson" ? SerializationType.Bson : SerializationType.Json;
            try
            {
                await _collidersService.ExportToLibrary(colliderId, format);
                _logger.Info("Collider exported to the device library.");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
