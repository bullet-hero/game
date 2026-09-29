using System;
using System.Collections.Generic;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Utils;
using BH.Services.GameEditor.Models;
using BH.Shared.Localization;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Settings;
using BH.Services.Shared;
using BH.Shared.Extensions;
using SimpleUITK;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Big modal editor for one CompositeShape - opened fresh to author a new shape, or pre-loaded
    /// (into a local working graph) to edit an existing one. Every edit touches only that graph;
    /// nothing becomes a LevelEditorOperation until Save, which is the one and only point this talks
    /// to LevelShapesService - a full create or a full replace, never per-edit.
    /// </summary>
    public class ShapeEditorView : View
    {
        // Undo is local and stack-based rather than routed through OperationBuffer, because nothing
        // in here has reached the level yet - there is no operation to undo. A modal that commits
        // once but cannot take back a misplaced point is miserable to use, and the whole graph at
        // these sizes is a few kilobytes, so snapshots are the cheap answer.
        private const int MaxUndoSteps = 64;

        private readonly LevelShapesService _shapesService;

        private readonly ILocalizedText _loc;

        private readonly ShapeMeshGraph _graph = new();
        private readonly ShapeMeshCanvas _canvas;

        private readonly List<ShapeMeshGraph.Snapshot> _undo = new();
        private readonly List<ShapeMeshGraph.Snapshot> _redo = new();

        private readonly Button _modePoints;
        private readonly Button _modeEdges;
        private readonly Button _modeDelete;
        private readonly Button _undoButton;
        private readonly Button _redoButton;
        private readonly Button _clear;
        private readonly Button _deletePoint;
        private readonly Button _save;
        private readonly Button _cancel;
        private readonly Button _close;

        private readonly TextField _nameField;
        private readonly Label _shapeIdLabel;
        private readonly Label _pointLabel;
        private readonly Label _statsLabel;
        private readonly Label _issuesLabel;
        private readonly FloatField _pointX;
        private readonly FloatField _pointY;

        private readonly KeybindingsService _keybindings;
        private IDisposable _cancelDisposable;

        private readonly CompositeDisposable _disposables = new(24);

        private ShapeId _shapeId;
        private Action _onSaved;

        public ShapeEditorView(LevelShapesService shapesService, EditorSettings settings, ILocalizedText loc,
            VisualElement root,
            KeybindingsService keybindings) : base(root)
        {
            _keybindings = keybindings;
            _loc = loc;
            _shapesService = shapesService;

            var canvasContainer = Root.Q<VisualElement>("shape-editor-canvas-container");
            _canvas = new ShapeMeshCanvas(settings, _graph)
            {
                style = { width = Length.Percent(100), height = Length.Percent(100) },
            };
            canvasContainer.Add(_canvas);

            _modePoints = Root.Q<Button>("shape-editor-mode-points");
            _modeEdges = Root.Q<Button>("shape-editor-mode-edges");
            _modeDelete = Root.Q<Button>("shape-editor-mode-delete");
            _undoButton = Root.Q<Button>("shape-editor-undo");
            _redoButton = Root.Q<Button>("shape-editor-redo");
            _clear = Root.Q<Button>("shape-editor-clear");
            _deletePoint = Root.Q<Button>("shape-editor-delete-point");
            _save = Root.Q<Button>("save");
            _cancel = Root.Q<Button>("cancel");
            _close = Root.Q<Button>("close");

            _nameField = Root.Q<TextField>("shape-editor-name");
            _shapeIdLabel = Root.Q<Label>("shape-editor-shape-id");
            _pointLabel = Root.Q<Label>("shape-editor-point-index");
            _statsLabel = Root.Q<Label>("shape-editor-stats");
            _issuesLabel = Root.Q<Label>("shape-editor-issues");
            _pointX = Root.Q<FloatField>("shape-editor-point-x");
            _pointY = Root.Q<FloatField>("shape-editor-point-y");
        }

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _modePoints.SubscribeCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Points)).AddTo(_disposables);
            _modeEdges.SubscribeCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Edges)).AddTo(_disposables);
            _modeDelete.SubscribeCallback<ClickEvent>(_ => SetMode(ShapeMeshCanvas.Mode.Delete)).AddTo(_disposables);

            _undoButton.SubscribeCallback<ClickEvent>(_ => Undo()).AddTo(_disposables);
            _redoButton.SubscribeCallback<ClickEvent>(_ => Redo()).AddTo(_disposables);
            _clear.SubscribeCallback<ClickEvent>(_ => ClearGraph()).AddTo(_disposables);
            _deletePoint.SubscribeCallback<ClickEvent>(_ => _canvas.DeleteSelected()).AddTo(_disposables);

            _save.SubscribeCallback<ClickEvent>(OnSaveClicked).AddTo(_disposables);
            _cancel.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            _close.SubscribeCallback<ClickEvent>(OnCancelClicked).AddTo(_disposables);
            Root.SubscribeBackdropClose(Hide).AddTo(_disposables);

            _pointX.SubscribeCallbackValue(_ => OnPointFieldChanged()).AddTo(_disposables);
            _pointY.SubscribeCallbackValue(_ => OnPointFieldChanged()).AddTo(_disposables);

            // The undo step is pushed by the canvas telling us an edit is ABOUT to happen, so a
            // snapshot is always the state before it - taking one after would record the result.
            _canvas.EditStarting.Subscribe(_ => PushUndo()).AddTo(_disposables);
            _canvas.Changed.Subscribe(_ => RefreshAll()).AddTo(_disposables);
            _canvas.SelectionChanged.Subscribe(_ => RefreshSelection()).AddTo(_disposables);

            SetMode(ShapeMeshCanvas.Mode.Points);
            RefreshAll();
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _cancelDisposable?.Dispose();
            _canvas.Dispose();
            _disposables.Dispose();
        }

        // Escape closes it, subscribed while shown and dropped when hidden - the shape every
        // modal in this project uses, see KeybindingsService.SubscribeCancelWindow.
        protected override void ShowImpl()
        {
            base.ShowImpl();
            _cancelDisposable = _keybindings.SubscribeCancelWindow(Hide);
        }

        // A window that stays closed for most of a session, and nothing in it lives on the
        // scheduler - the two conditions Docs/Plans/UI_PANEL_COST_PLAN.md sets for this.
        protected override bool DetachWhenHidden => true;

        protected override void HideImpl()
        {
            base.HideImpl();
            _cancelDisposable?.Dispose();
            _cancelDisposable = null;
            _shapeId = ShapeId.Null;
            _onSaved = null;
            _detachedSave = null;
            _detachedSource = null;
            _readOnly = false;
            _nameField.SetValueWithoutNotify(string.Empty);
            ClearGraph(recordUndo: false);
        }

        // THE LIBRARY'S WAY IN. A shape that lives in the personal library or a collection has no level
        // operation to go through, so Save hands the finished model to whoever opened it instead, and
        // the level is never touched. Read only (a Workshop collection) greys Save: the author can
        // look, and edits a copy of their own after "Copy to collection".
        private Action<CompositeShape> _detachedSave;
        private CompositeShape _detachedSource;
        private bool _readOnly;

        /// <summary> Opens a shape that lives outside the level - null for a new one. Save hands the
        /// result to <paramref name="save"/>; <paramref name="readOnly"/> only shows it. </summary>
        public void OpenDetached(CompositeShape shape, bool readOnly, Action<CompositeShape> save)
        {
            _detachedSave = save;
            _detachedSource = shape;
            _readOnly = readOnly;
            if (shape == null) OpenNew();
            else OpenExisting(shape.ShapeId, shape.ShapeName, shape.Vertices, shape.Indices);
            RefreshAll();
        }

        /// <summary> Opens the editor empty, for authoring a brand new shape. </summary>
        public void OpenNew(Action onSaved = null)
        {
            _shapeId = ShapeId.Null;
            _onSaved = onSaved;
            // NOT LOCALIZED, and not an oversight: this lands in the shape's Name, which is saved
            // into the level file. A default name is content the author then edits, not UI text -
            // translating it would put a Russian name inside a level opened anywhere else.
            _nameField.SetValueWithoutNotify("New Shape");
            ClearGraph(recordUndo: false);
            SetMode(ShapeMeshCanvas.Mode.Points);
            Show();
        }

        /// <summary> Opens the editor pre-loaded with an existing shape (into a local graph - nothing
        /// here touches the level until Save). </summary>
        public void OpenExisting(ShapeId shapeId, string shapeName,
            IReadOnlyList<Vector2Value> vertices, IReadOnlyList<int> indices, Action onSaved = null)
        {
            _shapeId = shapeId;
            _onSaved = onSaved;
            _nameField.SetValueWithoutNotify(shapeName);

            _undo.Clear();
            _redo.Clear();
            _graph.Load(vertices, indices);
            _canvas.Refresh();
            SetMode(ShapeMeshCanvas.Mode.Points);
            RefreshAll();
            Show();
        }

        #region Modes and undo

        // The `selected` class this used to toggle is styled by nothing, so the active mode was
        // invisible - and a modal editor whose every click does something different depending on an
        // invisible state is the one place that cannot afford it. `:checked` is the project's own
        // convention for a button showing a state (ButtonMaskGroupWrapper, TextAlignmentGridWrapper),
        // and `btn-check1` - which all three already wear - styles it.
        private void SetMode(ShapeMeshCanvas.Mode mode)
        {
            _canvas.ActiveMode = mode;
            _modePoints.SetCheckedPseudoState(mode == ShapeMeshCanvas.Mode.Points);
            _modeEdges.SetCheckedPseudoState(mode == ShapeMeshCanvas.Mode.Edges);
            _modeDelete.SetCheckedPseudoState(mode == ShapeMeshCanvas.Mode.Delete);
        }

        private void PushUndo()
        {
            _undo.Add(_graph.Capture());
            if (_undo.Count > MaxUndoSteps) _undo.RemoveAt(0);
            _redo.Clear();
        }

        private void Undo()
        {
            if (_undo.Count == 0) return;

            _redo.Add(_graph.Capture());
            var last = _undo.Count - 1;
            _graph.Restore(_undo[last]);
            _undo.RemoveAt(last);

            _canvas.Refresh();
            RefreshAll();
        }

        private void Redo()
        {
            if (_redo.Count == 0) return;

            _undo.Add(_graph.Capture());
            var last = _redo.Count - 1;
            _graph.Restore(_redo[last]);
            _redo.RemoveAt(last);

            _canvas.Refresh();
            RefreshAll();
        }

        private void ClearGraph(bool recordUndo = true)
        {
            if (recordUndo && _graph.PointCount > 0) PushUndo();
            _graph.Clear();
            _canvas.Refresh();
            RefreshAll();
        }

        #endregion

        #region Refresh

        private void RefreshAll()
        {
            _shapeIdLabel.text = _shapeId.IsEnabled()
                ? _loc.Get("editor_shape-editor_shape-id", _shapeId.value)
                : _loc.Get("settings_level-settings_shape-editor-shape-id");
            _statsLabel.text = _loc.Get("settings_level-settings_shape-editor-stats",
                _graph.PointCount, _graph.EdgeCount, _graph.TriangleCount);

            _undoButton.SetEnabled(_undo.Count > 0);
            _redoButton.SetEnabled(_redo.Count > 0);
            _clear.SetEnabled(_graph.PointCount > 0);

            RefreshSelection();
            RefreshIssues();
        }

        private void RefreshSelection()
        {
            var index = _canvas.SelectedPoint;
            var hasPoint = index >= 0 && index < _graph.PointCount;

            _deletePoint.SetEnabled(hasPoint);
            _pointX.SetEnabled(hasPoint);
            _pointY.SetEnabled(hasPoint);
            _pointLabel.text = hasPoint
                ? _loc.Get("editor_shape-editor_point-index", index)
                : _loc.Get("settings_level-settings_shape-editor-point-index");

            if (!hasPoint) return;

            var point = _graph.Points[index];
            _pointX.SetValueWithoutNotify(point.x);
            _pointY.SetValueWithoutNotify(point.y);
        }

        // Live, and deliberately never blocking. Everything listed here is something Save repairs on
        // its own; the author is being told what will happen, not asked to fix it. The single case
        // that does block - no triangles at all - is the one Save cannot invent its way out of.
        private void RefreshIssues()
        {
            if (_graph.TriangleCount == 0)
            {
                _issuesLabel.text = _graph.PointCount == 0
                    ? _loc.Get("editor_shape-editor_place-points")
                    : _loc.Get("editor_shape-editor_no-triangles");
                _save.SetEnabled(false);
                return;
            }

            _save.SetEnabled(!_readOnly);

            var report = Preview();
            _issuesLabel.text = report.IsClean
                ? string.Empty
                : _loc.Get("editor_shape-editor_on-save", report.Describe());
        }

        /// <summary> What Save would repair. Build works on freshly allocated lists and never
        /// touches the graph, so asking this on every edit costs nothing but the allocation. </summary>
        private ShapeGeometryReport Preview() => _graph.Build(out _, out _);

        private void OnPointFieldChanged()
        {
            if (_canvas.SelectedPoint < 0) return;

            _canvas.SetSelectedPoint(_pointX.value, _pointY.value);
            // Clamping happens inside the graph, so the field snaps back to whatever was stored.
            RefreshSelection();
        }

        #endregion

        private void OnSaveClicked(ClickEvent evt)
        {
            _graph.Build(out var vertices, out var indices);
            if (indices.Count < 3)
            {
                // Only reachable when everything drawn was degenerate - the button is already
                // disabled while no triangle exists at all.
                _issuesLabel.text = _loc.Get("editor_shape-editor_nothing-to-save");
                return;
            }

            var shapeName = _nameField.value;
            if (_detachedSave != null)
            {
                if (_readOnly) return;
                var shape = _detachedSource?.Copy() ?? new CompositeShape { ShapeId = ShapeId.NewGuid() };
                shape.ShapeName = shapeName;
                shape.Vertices = vertices;
                shape.Indices = indices;

                var sink = _detachedSave;
                Hide();
                sink(shape);
                return;
            }

            if (_shapeId.IsEnabled()) _shapesService.UpdateShape(_shapeId, shapeName, vertices, indices);
            else _shapesService.AddShape(shapeName, vertices, indices);

            var callback = _onSaved;
            Hide();
            callback?.Invoke();
        }

        private void OnCancelClicked(ClickEvent evt) => Hide();
    }
}