using System;
using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Settings;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Draggable gradient-bar editor for a GradientValue's ColorKeys/AlphaKeys - same interactive
    /// Painter2D shape as ShapeMeshCanvas/CurveEditCanvas, laid out as a horizontal bar
    /// (rasterized as adjacent filled rects sampling both key lists independently, since Painter2D
    /// has no native gradient fill) with diamond color-stop handles above it and triangular
    /// alpha-stop handles below it - Unity's own gradient editor layout. Color/alpha keys are two
    /// completely independent lists (matching UnityEngine.Gradient's own model and
    /// ValueRules.MaxGradientKeys, which caps each separately), so only one stop of either kind is
    /// ever selected at a time (see StopKind). Mode/ColorSpace aren't handled here - the owning
    /// GradientEditorView keeps those as plain DropdownFields and combines them with
    /// CopyColorKeys()/CopyAlphaKeys() to build the actual GradientValue.
    /// </summary>
    public class GradientEditCanvas : VisualElement, IDisposable
    {
        public enum StopKind { None, Color, Alpha }

        private const int BarSamples = 48;
        private const float HitSlopPx = 3f;

        private readonly EditorSettings _settings;

        private readonly List<GradientColorKeyValue> _colorKeys = new();
        private readonly List<GradientAlphaKeyValue> _alphaKeys = new();

        private StopKind _selectedKind = StopKind.None;
        private int _selectedIndex = -1;
        private StopKind _draggedKind = StopKind.None;
        private int _draggedIndex = -1;

        public int ColorCount => _colorKeys.Count;
        public int AlphaCount => _alphaKeys.Count;
        public StopKind SelectedKind => _selectedKind;
        public GradientColorKeyValue SelectedColorKey =>
            _selectedKind == StopKind.Color ? _colorKeys[_selectedIndex].Copy() : null;
        public GradientAlphaKeyValue SelectedAlphaKey =>
            _selectedKind == StopKind.Alpha ? _alphaKeys[_selectedIndex].Copy() : null;

        private readonly Subject<StopKind> _selectionChanged = new();
        private readonly Subject<Unit> _changed = new();
        /// <summary> Fires whenever the selected stop changes (including to/from None). </summary>
        public IObservable<StopKind> SelectionChanged => _selectionChanged;
        /// <summary> Fires whenever a color or alpha key is added/removed/moved/recolored. </summary>
        public IObservable<Unit> Changed => _changed;

        public GradientEditCanvas(EditorSettings settings)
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

        public void SetValue(GradientValue value)
        {
            _colorKeys.Clear();
            foreach (var key in value.ColorKeys)
                _colorKeys.Add(key.Copy());
            _colorKeys.Sort((a, b) => a.Time.CompareTo(b.Time));

            _alphaKeys.Clear();
            foreach (var key in value.AlphaKeys)
                _alphaKeys.Add(key.Copy());
            _alphaKeys.Sort((a, b) => a.Time.CompareTo(b.Time));

            SetSelected(StopKind.None, -1);
            MarkDirtyRepaint();
        }
        public void ClearCanvas()
        {
            _colorKeys.Clear();
            _alphaKeys.Clear();
            SetSelected(StopKind.None, -1);
            MarkDirtyRepaint();
        }

        public List<GradientColorKeyValue> CopyColorKeys() => _colorKeys.CopyList();
        public List<GradientAlphaKeyValue> CopyAlphaKeys() => _alphaKeys.CopyList();

        public void AddColorKey()
        {
            if (_colorKeys.Count >= ValueRules.MaxGradientKeys) return;

            var time = FindLargestGapMidpoint(_colorKeys.Count, i => _colorKeys[i].Time);
            var color = EvaluateColor(time);
            var key = new GradientColorKeyValue(color, time);

            var insertIndex = _colorKeys.FindIndex(k => k.Time > time);
            if (insertIndex < 0) insertIndex = _colorKeys.Count;
            _colorKeys.Insert(insertIndex, key);

            SetSelected(StopKind.Color, insertIndex);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }
        public void AddAlphaKey()
        {
            if (_alphaKeys.Count >= ValueRules.MaxGradientKeys) return;

            var time = FindLargestGapMidpoint(_alphaKeys.Count, i => _alphaKeys[i].Time);
            var alpha = EvaluateAlpha(time);
            var key = new GradientAlphaKeyValue(alpha, time);

            var insertIndex = _alphaKeys.FindIndex(k => k.Time > time);
            if (insertIndex < 0) insertIndex = _alphaKeys.Count;
            _alphaKeys.Insert(insertIndex, key);

            SetSelected(StopKind.Alpha, insertIndex);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }
        public void RemoveSelected()
        {
            switch (_selectedKind)
            {
                case StopKind.Color: _colorKeys.RemoveAt(_selectedIndex); break;
                case StopKind.Alpha: _alphaKeys.RemoveAt(_selectedIndex); break;
                default: return;
            }
            SetSelected(StopKind.None, -1);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        /// <summary> Sets the selected color stop's Time/RGBA directly (from the numeric detail fields) - RGBA already expected clamped [0,1] by the caller, matching ValueRules.MinColor/MaxColor. No-op if a color stop isn't selected. </summary>
        public void SetSelectedColor(float time, Color4Value color4)
        {
            if (_selectedKind != StopKind.Color) return;
            time = ClampStopTime(_selectedIndex, _colorKeys.Count, i => _colorKeys[i].Time, time);

            var key = _colorKeys[_selectedIndex];
            key.Time = time;
            key.Color4 = color4;

            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }
        /// <summary> Sets the selected alpha stop's Time/Alpha directly - Alpha already expected clamped [0,1] by the caller. No-op if an alpha stop isn't selected. </summary>
        public void SetSelectedAlpha(float time, float alpha)
        {
            if (_selectedKind != StopKind.Alpha) return;
            time = ClampStopTime(_selectedIndex, _alphaKeys.Count, i => _alphaKeys[i].Time, time);

            var key = _alphaKeys[_selectedIndex];
            key.Time = time;
            key.Alpha = alpha;

            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        private static float ClampStopTime(int index, int count, Func<int, float> timeAt, float time)
        {
            var minTime = index > 0 ? timeAt(index - 1) : 0f;
            var maxTime = index < count - 1 ? timeAt(index + 1) : 1f;
            return Mathf.Clamp(time, minTime, maxTime);
        }
        private static float FindLargestGapMidpoint(int count, Func<int, float> timeAt)
        {
            if (count == 0) return 0.5f;
            if (count == 1) return timeAt(0) < 0.5f ? 1f : 0f;

            var bestGap = -1f;
            var bestMid = 0.5f;
            for (var i = 0; i < count - 1; i++)
            {
                var gap = timeAt(i + 1) - timeAt(i);
                if (gap <= bestGap) continue;
                bestGap = gap;
                bestMid = (timeAt(i) + timeAt(i + 1)) * 0.5f;
            }
            return Mathf.Clamp01(bestMid);
        }

        // Both channels are evaluated independently (own key list, own nearest-neighbor lerp) -
        // matches UnityEngine.Gradient's own color/alpha separation. Mode (Blend/Fixed/
        // PerceptualBlend) isn't distinguished here - this is a preview-quality approximation
        // (plain linear blend), same "no exact runtime match required" situation the row-list UI
        // this replaces was already in (it had no preview at all).
        private Color4Value EvaluateColor(float time)
        {
            if (_colorKeys.Count == 0) return Color4Value.white;
            if (_colorKeys.Count == 1) return _colorKeys[0].Color4.Copy();

            for (var i = 0; i < _colorKeys.Count - 1; i++)
            {
                if (time > _colorKeys[i + 1].Time && i + 2 < _colorKeys.Count) continue;
                var a = _colorKeys[i];
                var b = _colorKeys[i + 1];
                var dt = b.Time - a.Time;
                var t = dt > 0f ? Mathf.Clamp01((time - a.Time) / dt) : 0f;
                return new Color4Value(
                    Mathf.Lerp(a.Color4.R, b.Color4.R, t),
                    Mathf.Lerp(a.Color4.G, b.Color4.G, t),
                    Mathf.Lerp(a.Color4.B, b.Color4.B, t),
                    Mathf.Lerp(a.Color4.A, b.Color4.A, t));
            }
            return _colorKeys[^1].Color4.Copy();
        }
        private float EvaluateAlpha(float time)
        {
            if (_alphaKeys.Count == 0) return 1f;
            if (_alphaKeys.Count == 1) return _alphaKeys[0].Alpha;

            for (var i = 0; i < _alphaKeys.Count - 1; i++)
            {
                if (time > _alphaKeys[i + 1].Time && i + 2 < _alphaKeys.Count) continue;
                var a = _alphaKeys[i];
                var b = _alphaKeys[i + 1];
                var dt = b.Time - a.Time;
                var t = dt > 0f ? Mathf.Clamp01((time - a.Time) / dt) : 0f;
                return Mathf.Lerp(a.Alpha, b.Alpha, t);
            }
            return _alphaKeys[^1].Alpha;
        }

        private void SetSelected(StopKind kind, int index)
        {
            if (_selectedKind == kind && _selectedIndex == index) return;
            _selectedKind = kind;
            _selectedIndex = index;
            _selectionChanged.OnNext(_selectedKind);
        }

        // ==================== Layout ====================

        private float BarTop => contentRect.height * 0.5f - _settings.Curves.GradientBarHeight * 0.5f;
        private float BarBottom => BarTop + _settings.Curves.GradientBarHeight;
        private float ColorHandleY => BarTop - _settings.Curves.GradientStopHandleRadius - 2f;
        private float AlphaHandleY => BarBottom + _settings.Curves.GradientStopHandleRadius + 2f;

        private float TimeToX(float time) => time * contentRect.width;
        private float XToTime(float x) => contentRect.width > 0f ? Mathf.Clamp01(x / contentRect.width) : 0f;

        // ==================== Input ====================

        private void OnPointerDown(PointerDownEvent evt)
        {
            var local = (Vector2)evt.localPosition;
            var radius = _settings.Curves.GradientStopHandleRadius + HitSlopPx;

            for (var i = 0; i < _colorKeys.Count; i++)
            {
                var p = new Vector2(TimeToX(_colorKeys[i].Time), ColorHandleY);
                if (Vector2.Distance(p, local) > radius) continue;
                StartDrag(StopKind.Color, i, evt);
                return;
            }
            for (var i = 0; i < _alphaKeys.Count; i++)
            {
                var p = new Vector2(TimeToX(_alphaKeys[i].Time), AlphaHandleY);
                if (Vector2.Distance(p, local) > radius) continue;
                StartDrag(StopKind.Alpha, i, evt);
                return;
            }

            SetSelected(StopKind.None, -1);
            MarkDirtyRepaint();
        }
        private void StartDrag(StopKind kind, int index, PointerDownEvent evt)
        {
            SetSelected(kind, index);
            _draggedKind = kind;
            _draggedIndex = index;
            this.CapturePointer(evt.pointerId);
            evt.StopPropagation();
            MarkDirtyRepaint();
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_draggedKind == StopKind.None) return;
            if (!this.HasPointerCapture(evt.pointerId)) return;

            var time = XToTime(((Vector2)evt.localPosition).x);
            switch (_draggedKind)
            {
                case StopKind.Color:
                    time = ClampStopTime(_draggedIndex, _colorKeys.Count, i => _colorKeys[i].Time, time);
                    _colorKeys[_draggedIndex].Time = time;
                    break;
                case StopKind.Alpha:
                    time = ClampStopTime(_draggedIndex, _alphaKeys.Count, i => _alphaKeys[i].Time, time);
                    _alphaKeys[_draggedIndex].Time = time;
                    break;
            }

            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
            evt.StopPropagation();
        }
        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_draggedKind == StopKind.None) return;
            _draggedKind = StopKind.None;
            _draggedIndex = -1;
            this.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        // ==================== Draw ====================

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var painter = ctx.painter2D;
            var width = contentRect.width;
            var barTop = BarTop;
            var barBottom = BarBottom;

            // Bar - Painter2D has no gradient fill, so rasterize as adjacent filled rects.
            var segmentWidth = width / BarSamples;
            for (var s = 0; s < BarSamples; s++)
            {
                var t = (s + 0.5f) / BarSamples;
                var color = EvaluateColor(t);
                var alpha = EvaluateAlpha(t);

                // ColorHDR.A is intentionally ignored here, matching UnityEngine.Gradient's own
                // semantics (GradientColorKey carries a full Color but its alpha is never read -
                // only GradientAlphaKey.alpha feeds the alpha channel). Multiplying the two
                // together would double-count alpha for any color key that isn't fully opaque.
                painter.fillColor = new Color(color.R, color.G, color.B, alpha);
                painter.BeginPath();
                painter.MoveTo(new Vector2(s * segmentWidth, barTop));
                painter.LineTo(new Vector2((s + 1) * segmentWidth, barTop));
                painter.LineTo(new Vector2((s + 1) * segmentWidth, barBottom));
                painter.LineTo(new Vector2(s * segmentWidth, barBottom));
                painter.ClosePath();
                painter.Fill();
            }

            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, barTop));
            painter.LineTo(new Vector2(width, barTop));
            painter.LineTo(new Vector2(width, barBottom));
            painter.LineTo(new Vector2(0f, barBottom));
            painter.ClosePath();
            painter.Stroke();

            for (var i = 0; i < _colorKeys.Count; i++)
                DrawDiamondHandle(painter, new Vector2(TimeToX(_colorKeys[i].Time), ColorHandleY),
                    _selectedKind == StopKind.Color && i == _selectedIndex);
            for (var i = 0; i < _alphaKeys.Count; i++)
                DrawTriangleHandle(painter, new Vector2(TimeToX(_alphaKeys[i].Time), AlphaHandleY),
                    _selectedKind == StopKind.Alpha && i == _selectedIndex);
        }
        private void DrawDiamondHandle(Painter2D painter, Vector2 p, bool selected)
        {
            var r = _settings.Curves.GradientStopHandleRadius;
            painter.fillColor = selected ? _settings.Curves.SelectedPointColor : _settings.Curves.PointColor;
            painter.BeginPath();
            painter.MoveTo(new Vector2(p.x, p.y - r));
            painter.LineTo(new Vector2(p.x + r, p.y));
            painter.LineTo(new Vector2(p.x, p.y + r));
            painter.LineTo(new Vector2(p.x - r, p.y));
            painter.ClosePath();
            painter.Fill();
        }
        private void DrawTriangleHandle(Painter2D painter, Vector2 p, bool selected)
        {
            var r = _settings.Curves.GradientStopHandleRadius;
            painter.fillColor = selected ? _settings.Curves.SelectedPointColor : _settings.Curves.PointColor;
            painter.BeginPath();
            painter.MoveTo(new Vector2(p.x, p.y - r));
            painter.LineTo(new Vector2(p.x + r, p.y + r));
            painter.LineTo(new Vector2(p.x - r, p.y + r));
            painter.ClosePath();
            painter.Fill();
        }
    }
}
