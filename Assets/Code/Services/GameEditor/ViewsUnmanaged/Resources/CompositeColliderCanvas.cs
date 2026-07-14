using System;
using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.Services.GameEditor.Settings;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using vertoker.CollisionDetection2D;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Square canvas mapping its local content rect to world space [-0.5, 0.5] x [-0.5, 0.5]
    /// (Y flipped so +Y is up, matching the game's convention, vs UI Toolkit's top-left-origin/
    /// +Y-down layout space). Draws every triangle as dim lines, the selected one bright plus
    /// draggable vertex handles; clicking inside a triangle selects it, only one at a time.
    ///
    /// Pure UI Toolkit (Painter2D via generateVisualContent) — no prior art for this in the
    /// codebase, this is the first custom-drawn VisualElement here.
    ///
    /// All edits here (add/remove/move a triangle/vertex) mutate only this element's own local
    /// working list — nothing here touches the level or the undo/redo buffer. The owning
    /// CompositeColliderEditorView reads Triangles back out and turns it into a single Add/Update
    /// operation on Save.
    /// </summary>
    public class CompositeColliderCanvas : VisualElement, IDisposable
    {
        private readonly EditorSettings _settings;

        private readonly List<TriangleCollider> _triangles = new();
        private int _selectedIndex = -1;
        private int _draggedVertex = -1;

        public IReadOnlyList<TriangleCollider> Triangles => _triangles;
        public int SelectedIndex => _selectedIndex;
        public TriangleCollider SelectedTriangle => _selectedIndex >= 0 ? _triangles[_selectedIndex] : null;

        private readonly Subject<int> _selectionChanged = new();
        private readonly Subject<Unit> _changed = new();

        /// <summary> Fires whenever the selected triangle changes (including to/from none, -1). </summary>
        public IObservable<int> SelectionChanged => _selectionChanged;
        /// <summary> Fires whenever the selected triangle's geometry changes (vertex drag or SetSelectedPoint). </summary>
        public IObservable<Unit> Changed => _changed;

        public CompositeColliderCanvas(EditorSettings settings)
        {
            _settings = settings;
            pickingMode = PickingMode.Position;
            generateVisualContent += OnGenerateVisualContent;

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
        }
        public void Dispose()
        {
            _selectionChanged.Dispose();
            _changed.Dispose();
        }

        public void SetTriangles(IEnumerable<TriangleCollider> triangles)
        {
            _triangles.Clear();
            _triangles.AddRange(triangles);
            SetSelected(-1);
            MarkDirtyRepaint();
        }
        public void AddTriangle(TriangleCollider triangle)
        {
            _triangles.Add(triangle);
            SetSelected(_triangles.Count - 1);
            MarkDirtyRepaint();
        }
        public void RemoveSelected()
        {
            if (_selectedIndex < 0) return;
            _triangles.RemoveAt(_selectedIndex);
            SetSelected(-1);
            MarkDirtyRepaint();
        }

        private void SetSelected(int index)
        {
            if (_selectedIndex == index) return;
            _selectedIndex = index;
            _selectionChanged.OnNext(_selectedIndex);
        }

        /// <summary> Moves one point (0/1/2) of the currently selected triangle, clamped to the [-0.5, 0.5] canvas bounds. No-op if nothing is selected. </summary>
        public void SetSelectedPoint(int pointIndex, float x, float y)
        {
            if (_selectedIndex < 0) return;

            x = Mathf.Clamp(x, -0.5f, 0.5f);
            y = Mathf.Clamp(y, -0.5f, 0.5f);

            var t = _triangles[_selectedIndex];
            switch (pointIndex)
            {
                case 0: t.Point1 = new Vector2Value(x, y); break;
                case 1: t.Point2 = new Vector2Value(x, y); break;
                case 2: t.Point3 = new Vector2Value(x, y); break;
            }
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        private Vector2 WorldToLocal(float x, float y)
        {
            var size = contentRect.size;
            return new Vector2((x + 0.5f) * size.x, (0.5f - y) * size.y);
        }
        private Vector2 LocalToWorld(Vector2 local)
        {
            var size = contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return Vector2.zero;
            return new Vector2(local.x / size.x - 0.5f, 0.5f - local.y / size.y);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            var local = (Vector2)evt.localPosition;

            // Dragging a vertex of the already-selected triangle takes priority over re-picking.
            if (_selectedIndex >= 0)
            {
                var t = _triangles[_selectedIndex];
                var points = new[] { t.Point1, t.Point2, t.Point3 };
                for (var i = 0; i < points.Length; i++)
                {
                    var screen = WorldToLocal(points[i].X, points[i].Y);
                    if (Vector2.Distance(screen, local) > _settings.ColliderVertexHandleRadius + 3f) continue;

                    _draggedVertex = i;
                    this.CapturePointer(evt.pointerId);
                    evt.StopPropagation();
                    return;
                }
            }

            var world = LocalToWorld(local);
            for (var i = 0; i < _triangles.Count; i++)
            {
                var t = _triangles[i];
                if (!CollisionDetection.PointTriangle(world.x, world.y,
                        t.Point1.X, t.Point1.Y, t.Point2.X, t.Point2.Y, t.Point3.X, t.Point3.Y)) continue;

                // Clicking the already-selected triangle again deselects it.
                SetSelected(i == _selectedIndex ? -1 : i);
                MarkDirtyRepaint();
                return;
            }

            SetSelected(-1);
            MarkDirtyRepaint();
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_draggedVertex < 0 || _selectedIndex < 0) return;
            if (!this.HasPointerCapture(evt.pointerId)) return;

            var world = LocalToWorld((Vector2)evt.localPosition);
            SetSelectedPoint(_draggedVertex, world.x, world.y);
            evt.StopPropagation();
        }
        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_draggedVertex < 0) return;
            _draggedVertex = -1;
            this.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var painter = ctx.painter2D;

            painter.strokeColor = _settings.ColliderDimColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, 0f));
            painter.LineTo(new Vector2(contentRect.width, 0f));
            painter.LineTo(new Vector2(contentRect.width, contentRect.height));
            painter.LineTo(new Vector2(0f, contentRect.height));
            painter.ClosePath();
            painter.Stroke();

            for (var i = 0; i < _triangles.Count; i++)
                DrawTriangle(painter, _triangles[i], i == _selectedIndex);
        }
        private void DrawTriangle(Painter2D painter, TriangleCollider t, bool selected)
        {
            var p1 = WorldToLocal(t.Point1.X, t.Point1.Y);
            var p2 = WorldToLocal(t.Point2.X, t.Point2.Y);
            var p3 = WorldToLocal(t.Point3.X, t.Point3.Y);

            painter.strokeColor = selected ? _settings.ColliderSelectedColor : _settings.ColliderDimColor;
            painter.lineWidth = selected ? 3f : 1.5f;
            painter.BeginPath();
            painter.MoveTo(p1);
            painter.LineTo(p2);
            painter.LineTo(p3);
            painter.ClosePath();
            painter.Stroke();

            if (!selected) return;

            DrawVertexHandle(painter, p1, _settings.ColliderPointColors[0], _settings.ColliderVertexHandleRadius);
            DrawVertexHandle(painter, p2, _settings.ColliderPointColors[1], _settings.ColliderVertexHandleRadius);
            DrawVertexHandle(painter, p3, _settings.ColliderPointColors[2], _settings.ColliderVertexHandleRadius);
        }
        private static void DrawVertexHandle(Painter2D painter, Vector2 p, Color color, float r)
        {
            painter.fillColor = color;
            painter.BeginPath();
            painter.MoveTo(new Vector2(p.x, p.y - r));
            painter.LineTo(new Vector2(p.x + r, p.y));
            painter.LineTo(new Vector2(p.x, p.y + r));
            painter.LineTo(new Vector2(p.x - r, p.y));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
