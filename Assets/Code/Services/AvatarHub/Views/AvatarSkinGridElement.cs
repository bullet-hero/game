using System;
using BH.SDK.Models;
using BH.SDK.Rules;
using UniRx;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.AvatarHub.Views
{
    // The skin is drawn by an AvatarSkinPreviewElement child; this element adds the cell lines on top and
    // turns a press or a drag into cells. A drag reports each cell once, as the pointer enters it.

    /// <summary> The skin editor's canvas: the skin with its grid over it, painted cell by cell. </summary>
    public class AvatarSkinGridElement : VisualElement, IDisposable
    {
        private static readonly Color LineColor = new(1f, 1f, 1f, 0.25f);

        private readonly AvatarSkinPreviewElement _preview = new() { Unchecked = true };
        private readonly VisualElement _lines = new();
        private readonly Subject<Vector2Int> _cellPressed = new();

        private AvatarSkin _skin;
        private int _pointer = -1;
        private Vector2Int _last = new(-1, -1);

        public AvatarSkinGridElement()
        {
            AddToClassList("avatar-hub-grid");
            pickingMode = PickingMode.Position;

            _preview.style.position = Position.Absolute;
            _preview.style.left = _preview.style.top = _preview.style.right = _preview.style.bottom = 0;
            Add(_preview);

            _lines.pickingMode = PickingMode.Ignore;
            _lines.style.position = Position.Absolute;
            _lines.style.left = _lines.style.top = _lines.style.right = _lines.style.bottom = 0;
            _lines.generateVisualContent += DrawLines;
            Add(_lines);

            RegisterCallback<PointerDownEvent>(OnPointerDown);
            RegisterCallback<PointerMoveEvent>(OnPointerMove);
            RegisterCallback<PointerUpEvent>(OnPointerUp);
            RegisterCallback<PointerCancelEvent>(_ => _pointer = -1);
            RegisterCallback<GeometryChangedEvent>(_ => _lines.MarkDirtyRepaint());
        }

        /// <summary> A cell pressed or dragged over: column, then row from the bottom. </summary>
        public IObservable<Vector2Int> CellPressed => _cellPressed;

        /// <summary> The skin shown; its grid decides the cells. </summary>
        public AvatarSkin Skin
        {
            get => _skin;
            set
            {
                _skin = value;
                _preview.Skin = value;
                _lines.MarkDirtyRepaint();
            }
        }

        /// <summary> Redraws after the shown skin was edited in place. </summary>
        public void Refresh() => Skin = _skin;

        public void Dispose() => _cellPressed.Dispose();

        // The preview draws the body in a square of the shorter side, centred, scaled by the skin's size;
        // the grid's longer side spans it and the cells are square (ShatterGridMath).
        private bool TryGetBox(out Rect box)
        {
            box = default;
            if (_skin == null || _skin.Columns <= 0 || _skin.Rows <= 0) return false;

            var rect = contentRect;
            var side = math.min(rect.width, rect.height) *
                       math.clamp(_skin.Size, AvatarSkinRules.MinBodySize, AvatarSkinRules.MaxBodySize);
            if (side <= 0f) return false;

            var cell = side / math.max(_skin.Columns, _skin.Rows);
            var width = cell * _skin.Columns;
            var height = cell * _skin.Rows;
            box = new Rect(rect.center.x - width * 0.5f, rect.center.y - height * 0.5f, width, height);
            return true;
        }

        private bool TryGetCell(Vector2 local, out Vector2Int cell)
        {
            cell = default;
            if (!TryGetBox(out var box) || !box.Contains(local)) return false;

            var column = (int)((local.x - box.x) / box.width * _skin.Columns);
            var row = (int)((box.yMax - local.y) / box.height * _skin.Rows);
            cell = new Vector2Int(math.clamp(column, 0, _skin.Columns - 1), math.clamp(row, 0, _skin.Rows - 1));
            return true;
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            if (evt.button != 0 || !TryGetCell(evt.localPosition, out var cell)) return;

            _pointer = evt.pointerId;
            _last = cell;
            _cellPressed.OnNext(cell);
            evt.StopPropagation();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (evt.pointerId != _pointer || !TryGetCell(evt.localPosition, out var cell) || cell == _last) return;

            _last = cell;
            _cellPressed.OnNext(cell);
        }

        private void OnPointerUp(PointerUpEvent evt)
        {
            if (evt.pointerId == _pointer) _pointer = -1;
        }

        private void DrawLines(MeshGenerationContext context)
        {
            if (!TryGetBox(out var box)) return;

            var painter = context.painter2D;
            painter.strokeColor = LineColor;
            painter.lineWidth = 1.5f;
            painter.BeginPath();
            for (var column = 0; column <= _skin.Columns; column++)
            {
                var x = box.x + box.width * column / _skin.Columns;
                painter.MoveTo(new Vector2(x, box.y));
                painter.LineTo(new Vector2(x, box.yMax));
            }

            for (var row = 0; row <= _skin.Rows; row++)
            {
                var y = box.y + box.height * row / _skin.Rows;
                painter.MoveTo(new Vector2(box.x, y));
                painter.LineTo(new Vector2(box.xMax, y));
            }

            painter.Stroke();
        }
    }
}
