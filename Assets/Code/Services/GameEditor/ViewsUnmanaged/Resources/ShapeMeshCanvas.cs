using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Settings;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Square canvas mapping its local content rect to shape space [-0.5, 0.5] x [-0.5, 0.5] (Y
    /// flipped so +Y is up, matching the game's convention, vs UI Toolkit's top-left-origin/+Y-down
    /// layout space). Draws the graph a <see cref="ShapeMeshGraph"/> holds: filled triangles, the
    /// edges between points, the points themselves.
    /// <br/><br/>
    /// All edits here mutate only the graph this element was handed - nothing touches the level or
    /// the undo/redo buffer. The owning ShapeEditorView reads the graph back out and turns it into a
    /// single Add/Update operation on Save.
    /// </summary>
    public class ShapeMeshCanvas : VisualElement, IDisposable
    {
        /// <summary> What a click does. Deliberately modal rather than modifier-driven: this is a
        /// touch-first project, and a chord is not expressible on a phone. </summary>
        public enum Mode
        {
            Points,
            Edges,
            Delete,
        }

        private readonly EditorSettings _settings;
        private readonly ShapeMeshGraph _graph;

        private readonly List<int> _loosePoints = new();
        private readonly List<ShapeMeshGraph.Edge> _looseEdges = new();

        private Mode _mode = Mode.Points;
        private int _selectedPoint = -1;
        private int _edgeStart = -1;
        private int _draggedPoint = -1;
        private bool _dragMoved;

        private readonly Subject<Unit> _changed = new();
        private readonly Subject<int> _selectionChanged = new();
        private readonly Subject<Unit> _editStarting = new();

        /// <summary> Fires after any edit to the graph. </summary>
        public IObservable<Unit> Changed => _changed;
        /// <summary> Fires when the selected point changes, including to none (-1). </summary>
        public IObservable<int> SelectionChanged => _selectionChanged;
        /// <summary> Fires immediately BEFORE an edit, so the owner can capture an undo step. A drag
        /// emits once, at the moment it starts, rather than once per moved pixel. </summary>
        public IObservable<Unit> EditStarting => _editStarting;

        public ShapeMeshGraph Graph => _graph;
        public int SelectedPoint => _selectedPoint;

        public Mode ActiveMode
        {
            get => _mode;
            set
            {
                if (_mode == value) return;
                _mode = value;
                // Half-finished gestures do not survive a mode change: a dangling edge start would
                // otherwise connect two points the author picked several clicks apart.
                _edgeStart = -1;
                MarkDirtyRepaint();
            }
        }

        public ShapeMeshCanvas(EditorSettings settings, ShapeMeshGraph graph)
        {
            _settings = settings;
            _graph = graph;

            pickingMode = PickingMode.Position;
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
        }
        public void Dispose()
        {
            _changed.Dispose();
            _selectionChanged.Dispose();
            _editStarting.Dispose();
        }

        /// <summary> Drops selection and any half-drawn edge, then repaints. Call after replacing the
        /// graph's contents from outside. </summary>
        public void Refresh()
        {
            SetSelected(-1);
            _edgeStart = -1;
            _draggedPoint = -1;
            MarkDirtyRepaint();
        }

        /// <summary> Moves the selected point, from the coordinate fields. </summary>
        public void SetSelectedPoint(float x, float y)
        {
            if (_selectedPoint < 0) return;

            _editStarting.OnNext(Unit.Default);
            _graph.MovePoint(_selectedPoint, new float2(x, y));
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        /// <summary> Deletes the selected point and everything attached to it. </summary>
        public void DeleteSelected()
        {
            if (_selectedPoint < 0) return;

            _editStarting.OnNext(Unit.Default);
            _graph.RemovePoint(_selectedPoint);
            SetSelected(-1);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        #region Input

        private void OnPointerDown(PointerDownEvent evt)
        {
            var local = (Vector2)evt.localPosition;
            var world = LocalToShape(local);
            var pickRadius = ScreenToShapeDistance(_settings.ShapeEditor.PointHandleRadius + 4f);

            switch (_mode)
            {
                case Mode.Points: PointsDown(evt, world, pickRadius); break;
                case Mode.Edges: EdgesDown(world, pickRadius); break;
                case Mode.Delete: DeleteDown(world, pickRadius); break;
            }

            MarkDirtyRepaint();
        }

        private void PointsDown(PointerDownEvent evt, float2 world, float pickRadius)
        {
            var hit = _graph.FindPoint(world, pickRadius);
            if (hit >= 0)
            {
                SetSelected(hit);
                _draggedPoint = hit;
                _dragMoved = false;
                this.CapturePointer(evt.pointerId);
                evt.StopPropagation();
                return;
            }

            // Empty space with a point selected DESELECTS instead of adding one. The coordinate
            // fields and Delete Point below the canvas act on the selection, and there was no
            // gesture that ended it short of deleting the point they were editing. Adding still
            // costs one click - two only in the moment right after a selection.
            if (_selectedPoint >= 0)
            {
                SetSelected(-1);
                return;
            }

            _editStarting.OnNext(Unit.Default);
            var added = _graph.AddPoint(world);
            if (added < 0) return; // at the point cap

            SetSelected(added);
            _changed.OnNext(Unit.Default);
        }

        // Two clicks make an edge, and the first click is remembered rather than dragged from: a
        // drag gesture is already spoken for by moving a point, and on touch a precise drag between
        // two small targets is far harder than two taps.
        private void EdgesDown(float2 world, float pickRadius)
        {
            var hit = _graph.FindPoint(world, pickRadius);
            if (hit < 0)
            {
                // Clicking an existing edge in edge mode removes it - the same "click it again to
                // undo it" shape the point mode has for selection.
                if (_graph.FindEdge(world, ScreenToShapeDistance(6f), out var edge))
                {
                    _editStarting.OnNext(Unit.Default);
                    _graph.RemoveEdge(edge.A, edge.B);
                    _changed.OnNext(Unit.Default);
                }
                _edgeStart = -1;
                return;
            }

            if (_edgeStart < 0)
            {
                _edgeStart = hit;
                SetSelected(hit);
                return;
            }

            if (_edgeStart != hit)
            {
                _editStarting.OnNext(Unit.Default);
                _graph.AddEdge(_edgeStart, hit);
                _changed.OnNext(Unit.Default);
            }

            // Chaining: the point just connected becomes the next edge's start, so drawing an
            // outline is one tap per corner instead of two.
            _edgeStart = hit;
            SetSelected(hit);
        }

        private void DeleteDown(float2 world, float pickRadius)
        {
            var hit = _graph.FindPoint(world, pickRadius);
            if (hit >= 0)
            {
                _editStarting.OnNext(Unit.Default);
                _graph.RemovePoint(hit);
                SetSelected(-1);
                _changed.OnNext(Unit.Default);
                return;
            }

            if (!_graph.FindEdge(world, ScreenToShapeDistance(6f), out var edge)) return;

            _editStarting.OnNext(Unit.Default);
            _graph.RemoveEdge(edge.A, edge.B);
            _changed.OnNext(Unit.Default);
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_draggedPoint < 0) return;
            if (!this.HasPointerCapture(evt.pointerId)) return;

            // The undo step is captured once, on the first pixel of movement - not on pointer down,
            // which would push a step for every click that merely selects.
            if (!_dragMoved)
            {
                _dragMoved = true;
                _editStarting.OnNext(Unit.Default);
            }

            var world = Snap(LocalToShape((Vector2)evt.localPosition));
            _graph.MovePoint(_draggedPoint, world);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
            evt.StopPropagation();
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_draggedPoint < 0) return;

            _draggedPoint = -1;
            _dragMoved = false;
            this.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void SetSelected(int index)
        {
            if (_selectedPoint == index) return;
            _selectedPoint = index;
            _selectionChanged.OnNext(_selectedPoint);
        }

        private float2 Snap(float2 point)
        {
            var step = _settings.ShapeEditor.GridSnapStep;
            if (step <= 0f) return point;
            return new float2(math.round(point.x / step) * step, math.round(point.y / step) * step);
        }

        #endregion

        #region Coordinates

        private Vector2 ShapeToLocal(float2 point)
        {
            var size = contentRect.size;
            return new Vector2((point.x + 0.5f) * size.x, (0.5f - point.y) * size.y);
        }
        private float2 LocalToShape(Vector2 local)
        {
            var size = contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return float2.zero;
            return new float2(local.x / size.x - 0.5f, 0.5f - local.y / size.y);
        }
        /// <summary> A pixel radius expressed in shape units, so hit-testing stays the same on-screen
        /// size whatever the panel is scaled to. </summary>
        private float ScreenToShapeDistance(float pixels)
        {
            var size = contentRect.size;
            var extent = Mathf.Max(size.x, size.y);
            return extent <= 0f ? 0.02f : pixels / extent;
        }

        #endregion

        #region Drawing

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var painter = ctx.painter2D;

            DrawBorder(painter);

            _graph.FindLoosePoints(_loosePoints);
            _graph.FindLooseEdges(_looseEdges);

            // Painted back to front: fills, then the edges over them, then the points on top - the
            // author is aiming at points, so nothing may cover them.
            foreach (var triangle in _graph.Triangles) DrawTriangle(painter, triangle);
            foreach (var edge in _graph.Edges) DrawEdge(painter, edge);
            for (var i = 0; i < _graph.PointCount; i++) DrawPoint(painter, i);
        }

        private void DrawBorder(Painter2D painter)
        {
            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, 0f));
            painter.LineTo(new Vector2(contentRect.width, 0f));
            painter.LineTo(new Vector2(contentRect.width, contentRect.height));
            painter.LineTo(new Vector2(0f, contentRect.height));
            painter.ClosePath();
            painter.Stroke();
        }

        private void DrawTriangle(Painter2D painter, int3 triangle)
        {
            var a = ShapeToLocal(_graph.Points[triangle.x]);
            var b = ShapeToLocal(_graph.Points[triangle.y]);
            var c = ShapeToLocal(_graph.Points[triangle.z]);

            painter.fillColor = _settings.ShapeEditor.TriangleFillColor;
            painter.BeginPath();
            painter.MoveTo(a);
            painter.LineTo(b);
            painter.LineTo(c);
            painter.ClosePath();
            painter.Fill();
        }

        private void DrawEdge(Painter2D painter, ShapeMeshGraph.Edge edge)
        {
            var loose = _looseEdges.Contains(edge);
            var pending = _edgeStart >= 0 && edge.Contains(_edgeStart);

            painter.strokeColor = loose ? _settings.ShapeEditor.InvalidColor : _settings.ShapeEditor.EdgeColor;
            painter.lineWidth = pending ? 3f : 2f;
            painter.BeginPath();
            painter.MoveTo(ShapeToLocal(_graph.Points[edge.A]));
            painter.LineTo(ShapeToLocal(_graph.Points[edge.B]));
            painter.Stroke();
        }

        private void DrawPoint(Painter2D painter, int index)
        {
            var position = ShapeToLocal(_graph.Points[index]);
            var radius = _settings.ShapeEditor.PointHandleRadius;

            var color = _settings.ShapeEditor.EdgeColor;
            if (_loosePoints.Contains(index)) color = _settings.ShapeEditor.InvalidColor;
            if (index == _selectedPoint || index == _edgeStart) color = _settings.ShapeEditor.SelectedColor;

            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(position.x, position.y - radius));
            painter.LineTo(new Vector2(position.x + radius, position.y));
            painter.LineTo(new Vector2(position.x, position.y + radius));
            painter.LineTo(new Vector2(position.x - radius, position.y));
            painter.ClosePath();
            painter.Fill();
        }

        #endregion
    }
}
