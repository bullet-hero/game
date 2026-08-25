using System;
using System.Collections.Generic;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Services.GameEditor.Settings;
using BH.Shared.Utils;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.ViewsUnmanaged.Resources
{
    /// <summary>
    /// Draggable-point graph editor for a CurveValue's KeyFrames - same interactive Painter2D
    /// shape as ShapeMeshCanvas (nearest-handle hit test, PointerDown/Move/Up drag via
    /// CapturePointer, UniRx Changed/SelectionChanged outputs), adapted for a fixed [0,1] time
    /// axis and an auto-fit value axis instead of a fixed [-0.5,0.5] world square. Pre/PostWrapMode
    /// aren't handled here - the owning CurveEditorView keeps those as plain DropdownFields and
    /// combines them with CopyKeys() to build the actual CurveValue, same split GradientEditCanvas
    /// uses for Mode/ColorSpace. Tangent/weighted-mode handle editing is out of scope - every key
    /// stays Free tangent/None weighted, matching the row-list UI this replaces (see
    /// CurveMath.Evaluate for how the drawn line samples between keys with those tangents).
    /// </summary>
    public class CurveEditCanvas : VisualElement, IDisposable
    {
        private const int SamplesPerSegment = 32;
        private const float ValuePaddingPercent = 0.1f;
        private const float MinValueSpan = 1f;
        private const float HitSlopPx = 3f;

        private readonly EditorSettings _settings;

        private readonly List<CurveKeyframeValue> _keys = new();
        private int _selectedIndex = -1;
        private int _draggedIndex = -1;

        private float _valueMin;
        private float _valueMax = 1f;

        public int Count => _keys.Count;
        public int SelectedIndex => _selectedIndex;
        /// <summary> A defensive copy - mutating this doesn't touch the canvas's own working state, see SetSelectedKey. </summary>
        public CurveKeyframeValue SelectedKey => _selectedIndex >= 0 ? _keys[_selectedIndex].Copy() : null;

        private readonly Subject<int> _selectionChanged = new();
        private readonly Subject<Unit> _changed = new();
        /// <summary> Fires whenever the selected key changes (including to/from none, -1). </summary>
        public IObservable<int> SelectionChanged => _selectionChanged;
        /// <summary> Fires whenever a key is added/removed/moved. </summary>
        public IObservable<Unit> Changed => _changed;

        public CurveEditCanvas(EditorSettings settings)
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

        public void SetValue(CurveValue value)
        {
            _keys.Clear();
            foreach (var key in value.KeyFrames)
                _keys.Add(key.Copy());
            _keys.Sort((a, b) => a.Time.CompareTo(b.Time));

            RecalculateValueRange();
            SetSelected(-1);
            MarkDirtyRepaint();
        }
        public void ClearCanvas()
        {
            _keys.Clear();
            SetSelected(-1);
            MarkDirtyRepaint();
        }

        /// <summary> Deep-copied working keys, sorted by Time - for the owning view to build a fresh CurveValue on every Changed. </summary>
        public List<CurveKeyframeValue> CopyKeys() => _keys.CopyList();

        public void AddKey()
        {
            if (_keys.Count >= ValueRules.MaxCurveKeys) return;

            var time = FindLargestGapMidpoint();
            var value = EvaluateAt(time);
            var key = new CurveKeyframeValue(time, value);

            var insertIndex = _keys.FindIndex(k => k.Time > time);
            if (insertIndex < 0) insertIndex = _keys.Count;
            _keys.Insert(insertIndex, key);

            RecalculateValueRange();
            SetSelected(insertIndex);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }
        public void RemoveSelected()
        {
            if (_selectedIndex < 0) return;
            _keys.RemoveAt(_selectedIndex);
            RecalculateValueRange();
            SetSelected(-1);
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        /// <summary> Sets the selected key's Time/Value directly (from numeric detail fields) - clamped/ordered the same way a drag is. No-op if nothing is selected. </summary>
        public void SetSelectedKey(float time, float value) => MoveKey(_selectedIndex, time, value);

        private void MoveKey(int index, float time, float value)
        {
            if (index < 0 || index >= _keys.Count) return;

            // Can't cross a neighbor - keeps the list sorted without needing to re-resolve which
            // key a live drag is tracking after a reorder.
            var minTime = index > 0 ? _keys[index - 1].Time : 0f;
            var maxTime = index < _keys.Count - 1 ? _keys[index + 1].Time : 1f;
            time = Mathf.Clamp(time, minTime, maxTime);
            value = Mathf.Clamp(value, ValueRules.MinFloatValue, ValueRules.MaxFloatValue);

            var key = _keys[index];
            key.Time = time;
            key.Value = value;

            RecalculateValueRange();
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        private float FindLargestGapMidpoint()
        {
            if (_keys.Count == 0) return 0.5f;
            if (_keys.Count == 1) return _keys[0].Time < 0.5f ? 1f : 0f;

            var bestGap = -1f;
            var bestMid = 0.5f;
            for (var i = 0; i < _keys.Count - 1; i++)
            {
                var gap = _keys[i + 1].Time - _keys[i].Time;
                if (gap <= bestGap) continue;
                bestGap = gap;
                bestMid = (_keys[i].Time + _keys[i + 1].Time) * 0.5f;
            }
            return Mathf.Clamp01(bestMid);
        }
        private float EvaluateAt(float time)
        {
            if (_keys.Count == 0) return 0f;
            if (_keys.Count == 1) return _keys[0].Value;

            for (var i = 0; i < _keys.Count - 1; i++)
            {
                if (time > _keys[i + 1].Time && i + 2 < _keys.Count) continue;
                return CurveMath.Evaluate(_keys[i], _keys[i + 1], time);
            }
            return _keys[^1].Value;
        }

        private void RecalculateValueRange()
        {
            if (_keys.Count == 0)
            {
                _valueMin = 0f;
                _valueMax = 1f;
                return;
            }

            var min = _keys[0].Value;
            var max = _keys[0].Value;
            for (var i = 1; i < _keys.Count; i++)
            {
                min = Mathf.Min(min, _keys[i].Value);
                max = Mathf.Max(max, _keys[i].Value);
            }

            var span = Mathf.Max(max - min, MinValueSpan);
            var pad = span * ValuePaddingPercent;
            var center = (min + max) * 0.5f;
            _valueMin = center - span * 0.5f - pad;
            _valueMax = center + span * 0.5f + pad;
        }

        private void SetSelected(int index)
        {
            if (_selectedIndex == index) return;
            _selectedIndex = index;
            _selectionChanged.OnNext(_selectedIndex);
        }

        private Vector2 WorldToLocal(float time, float value)
        {
            var size = contentRect.size;
            var x = time * size.x;
            var t = (value - _valueMin) / (_valueMax - _valueMin);
            var y = (1f - t) * size.y;
            return new Vector2(x, y);
        }
        private Vector2 LocalToWorld(Vector2 local)
        {
            var size = contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return Vector2.zero;
            var time = local.x / size.x;
            var t = 1f - local.y / size.y;
            var value = _valueMin + t * (_valueMax - _valueMin);
            return new Vector2(time, value);
        }

        private void OnPointerDown(PointerDownEvent evt)
        {
            var local = (Vector2)evt.localPosition;

            for (var i = 0; i < _keys.Count; i++)
            {
                var screen = WorldToLocal(_keys[i].Time, _keys[i].Value);
                if (Vector2.Distance(screen, local) > _settings.Curves.PointHandleRadius + HitSlopPx) continue;

                SetSelected(i);
                _draggedIndex = i;
                this.CapturePointer(evt.pointerId);
                evt.StopPropagation();
                MarkDirtyRepaint();
                return;
            }

            SetSelected(-1);
            MarkDirtyRepaint();
        }
        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_draggedIndex < 0) return;
            if (!this.HasPointerCapture(evt.pointerId)) return;

            var world = LocalToWorld((Vector2)evt.localPosition);
            MoveKey(_draggedIndex, world.x, world.y);
            evt.StopPropagation();
        }
        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_draggedIndex < 0) return;
            _draggedIndex = -1;
            this.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
        }

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var painter = ctx.painter2D;

            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(new Vector2(0f, 0f));
            painter.LineTo(new Vector2(contentRect.width, 0f));
            painter.LineTo(new Vector2(contentRect.width, contentRect.height));
            painter.LineTo(new Vector2(0f, contentRect.height));
            painter.ClosePath();
            painter.Stroke();

            if (_keys.Count == 0) return;

            painter.strokeColor = _settings.Curves.LineColor;
            painter.lineWidth = _settings.Curves.LineWidth;
            painter.BeginPath();
            if (_keys.Count == 1)
            {
                var p = WorldToLocal(_keys[0].Time, _keys[0].Value);
                painter.MoveTo(new Vector2(0f, p.y));
                painter.LineTo(new Vector2(contentRect.width, p.y));
            }
            else
            {
                var first = true;
                for (var i = 0; i < _keys.Count - 1; i++)
                {
                    for (var s = 0; s <= SamplesPerSegment; s++)
                    {
                        var t = Mathf.Lerp(_keys[i].Time, _keys[i + 1].Time, s / (float)SamplesPerSegment);
                        var value = CurveMath.Evaluate(_keys[i], _keys[i + 1], t);
                        var p = WorldToLocal(t, value);
                        if (first) { painter.MoveTo(p); first = false; }
                        else painter.LineTo(p);
                    }
                }
            }
            painter.Stroke();

            for (var i = 0; i < _keys.Count; i++)
                DrawHandle(painter, WorldToLocal(_keys[i].Time, _keys[i].Value), i == _selectedIndex);
        }
        private void DrawHandle(Painter2D painter, Vector2 p, bool selected)
        {
            var r = _settings.Curves.PointHandleRadius;
            painter.fillColor = selected ? _settings.Curves.SelectedPointColor : _settings.Curves.PointColor;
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
