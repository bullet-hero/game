using System;
using System.Collections.Generic;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services;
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
    /// Lists the current level's CompositeShapes. Doesn't fit BaseLevelResourceView (no
    /// file/URI/browse/reimport concept - shapes are pure in-editor-authored data) so it's a
    /// standalone View; Add/Edit both hand off to ShapeEditorView, Remove goes
    /// straight through LevelShapesService. Import/Export bridge to the device-wide
    /// ShapeLibraryService via ShapeLibraryBrowserView, same shape as LevelThemesView/
    /// LevelEffectsView.
    /// </summary>
    public class LevelShapesView : View
    {
        private readonly ILocalizedText _text;
        private readonly GameData _gameData;
        private readonly LevelShapesService _shapesService;
        private readonly ShapeEditorView _editor;
        private readonly ShapeLibraryBrowserView _libraryBrowser;
        private readonly EditorSettings _editorSettings;
        private readonly UserLogger _logger;
        private readonly BusyGateService _busy;

        private readonly ListView _list;
        private readonly Button _add;
        private readonly Button _import;

        // Level.Resources.CompositeShapes is a Dictionary<ShapeId,CompositeShape> (unordered,
        // not IList) - ListView needs an IList itemsSource, so this is a snapshot rebuilt in
        // Refresh() and read positionally in BindItem - same approach as LevelThemesView.
        private readonly List<CompositeShape> _shapes = new();

        private readonly CompositeDisposable _disposables = new(8);

        private readonly ResourceDeleteConfirmView _deleteConfirm;

        public LevelShapesView(GameData gameData, LevelShapesService shapesService,
            ShapeEditorView editor, ShapeLibraryBrowserView libraryBrowser, EditorSettings editorSettings,
            UserLogger logger, BusyGateService busy, ResourceDeleteConfirmView deleteConfirm,
            ILocalizedText text, VisualElement root)
            : base(root)
        {
            _busy = busy;
            _text = text;
            _gameData = gameData;
            _shapesService = shapesService;
            _editor = editor;
            _libraryBrowser = libraryBrowser;
            _editorSettings = editorSettings;
            _logger = logger;

            _list = Root.Q<ListView>("resources-shapes-list");
            _add = Root.Q<Button>("resources-shapes-add");
            _import = Root.Q<Button>("resources-shapes-import");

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
        // Docs/Plans/UI_PANEL_COST_PLAN.md sets the conditions.
        protected override bool DetachWhenHidden => true;

        protected override void ShowImpl()
        {
            base.ShowImpl();
            Refresh();
        }

        private void Refresh()
        {
            if (!_gameData.ValidLevel) return;
            _shapes.Clear();
            _shapes.AddRange(_gameData.Level.Resources.CompositeShapes.Values);
            _list.itemsSource = _shapes;
            _list.RefreshItems();
        }

        // Same "wire once in MakeItem, repoint via ItemState in BindItem" pattern as
        // BaseLevelResourceView - avoids stacking click handlers on pooled/reused rows. The row
        // itself is the "open editor" button; remove stops propagation so it doesn't also open it.
        private VisualElement MakeItem()
        {
            var element = _editorSettings.Templates.LevelShapeItem.Instantiate();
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
            var shape = _shapes[index];
            var name = string.IsNullOrEmpty(shape.ShapeName) ? "(unnamed)" : shape.ShapeName;
            element.Q<Label>("name").text = _text.Get("editor_shapes_row", name, shape.ShapeId.value,
                shape.TriangleCount);

            var state = (ItemState)element.userData;
            state.OnEdit = () => _editor.OpenExisting(shape.ShapeId, shape.ShapeName,
                shape.Vertices, shape.Indices, Refresh);
            state.OnExport = () => ExportShape(shape.ShapeId);
            // ASKED ONLY WHEN SOMETHING STILL POINTS AT IT - a resource nothing references is
            // deleted straight through, since a confirmation that always appears is one an
            // author learns to dismiss without reading. ResourceDeleteConfirmView's own header
            // carries why this is not the app-wide DangerousActionView.
            state.OnRemove = () =>
            {
                var references = ResourceReferenceUtils.CountShapeReferences(_gameData.Level, shape.ShapeId);
                if (references <= 0)
                {
                    _shapesService.RemoveShape(shape.ShapeId);
                    Refresh();
                    return;
                }

                _deleteConfirm.Ask(references, () =>
                {
                    _shapesService.RemoveShape(shape.ShapeId);
                    Refresh();
                });
            };
        }

        private void OnAddClicked(ClickEvent evt) => _editor.OpenNew(Refresh);
        private void OnImportClicked(ClickEvent evt) => _libraryBrowser.Open(Refresh);

        // ONE EXPORT AT A TIME. The library service refuses to overwrite by testing for the
        // file BEFORE writing it, so two presses both pass that test while the first write is
        // still in flight - two concurrent writes to one path, and the entry added to the
        // library list twice. The row button is pooled and rebound, so the busy slot is the
        // whole guard here; there is no fixed button to grey.
        private async void ExportShape(ShapeId shapeId)
        {
            if (!_busy.TryEnter(out var slot)) return;
            using var _ = slot;

            try
            {
                await _shapesService.ExportToLibrary(shapeId);
                _logger.InfoKey("editor_shapes_exported-library");
            }
            catch (InvalidOperationException e)
            {
                _logger.Error(e.Message);
            }
        }
    }
}
