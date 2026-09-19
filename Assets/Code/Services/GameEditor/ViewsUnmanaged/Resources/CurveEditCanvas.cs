using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Values;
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
    /// uses for Mode/ColorSpace. A key's two tangents ARE editable here, as the Bezier control
    /// points they are - see TryGetTangentHandle - and CurveMath.Evaluate is what the drawn line
    /// samples with, weights included, so the preview and what plays are the same curve.
    /// </summary>
    public class CurveEditCanvas : VisualElement, IDisposable
    {
        private const int SamplesPerSegment = 32;
        private const float ValuePaddingPercent = 0.1f;
        private const float MinValueSpan = 1f;
        private const float HitSlopPx = 3f;

        // A tangent handle is drawn smaller than the key it belongs to, so the two read as different
        // kinds of thing at a glance rather than as two points of the same curve.
        private const float TangentHandleScale = 0.7f;

        // A weight may not collapse to nothing: a handle at zero reach has no direction left to drag
        // it back by, and the segment's Bezier degenerates onto its own endpoint.
        private const float MinWeight = 0.02f;

        // Below this a drag is vertical enough that the slope it implies is meaningless, and letting
        // it through sends the tangent to an arbitrary huge number for one pointer sample.
        private const float MinDragTime = 1e-4f;

        private enum Handle { None, Key, TangentIn, TangentOut }

        private readonly EditorSettings _settings;

        private readonly List<CurveKeyframeValue> _keys = new();
        private int _selectedIndex = -1;
        private int _draggedIndex = -1;
        private Handle _draggedHandle = Handle.None;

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

        // SMOOTHING IS APPLIED THE MOMENT BROKENNESS IS TURNED OFF, not left for the next drag. The
        // two tangents are already different numbers when an imported preset arrives broken, so a
        // key that says "smooth" while holding two different slopes would draw a corner and describe
        // itself as not having one. Averaging is what Unity does, and it keeps the curve heading in
        // the direction it was going through that point.

        /// <summary> Sets whether the selected key's two tangents are meant to differ. Turning it
        /// off averages them, so the key becomes the smooth one it now claims to be. </summary>
        public void SetSelectedBrokenTangents(bool broken)
        {
            if (_selectedIndex < 0) return;

            var key = _keys[_selectedIndex];
            if (key.BrokenTangents == broken) return;

            key.BrokenTangents = broken;
            if (!broken)
            {
                var averaged = (key.InTangent + key.OutTangent) * 0.5f;
                key.InTangent = averaged;
                key.OutTangent = averaged;
            }

            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        // A side that has just become weighted starts at CurveMath.DefaultWeight rather than at
        // whatever number the field happened to hold, because that is the one weight at which a
        // weighted segment and an unweighted one are the same curve - so ticking the box moves
        // nothing on screen, and the author drags on from where they already were.

        /// <summary> Sets which of the selected key's sides honour their own weight. </summary>
        public void SetSelectedWeightedMode(CurveWeightedMode mode)
        {
            if (_selectedIndex < 0) return;

            var key = _keys[_selectedIndex];
            if (key.WeightedMode == mode) return;

            var addedIn = (mode & CurveWeightedMode.In) != 0 && (key.WeightedMode & CurveWeightedMode.In) == 0;
            var addedOut = (mode & CurveWeightedMode.Out) != 0 && (key.WeightedMode & CurveWeightedMode.Out) == 0;

            key.WeightedMode = mode;
            if (addedIn) key.InWeight = CurveMath.DefaultWeight;
            if (addedOut) key.OutWeight = CurveMath.DefaultWeight;

            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

        // WHERE A TANGENT HANDLE SITS IS THE BEZIER CONTROL POINT ITSELF, not a fixed number of
        // pixels along the slope. That is what makes a weight draggable at all - the handle's
        // distance from its key IS the weight - and it is also why an unweighted handle still moves
        // when a neighbouring key does: at DefaultWeight it reaches exactly one third of the
        // segment, which is the reach an unweighted tangent actually has (see CurveMath).
        //
        // A side with no neighbour has no segment and therefore no handle: the first key's In and
        // the last key's Out shape nothing at all.
        private bool TryGetTangentHandle(int index, bool outgoing, out Vector2 world)
        {
            world = Vector2.zero;
            if (index < 0 || index >= _keys.Count) return false;

            var neighbourIndex = outgoing ? index + 1 : index - 1;
            if (neighbourIndex < 0 || neighbourIndex >= _keys.Count) return false;

            var key = _keys[index];
            var dt = Mathf.Abs(_keys[neighbourIndex].Time - key.Time);
            if (dt <= 0f) return false;

            var side = outgoing ? CurveWeightedMode.Out : CurveWeightedMode.In;
            var weight = (key.WeightedMode & side) != 0
                ? Mathf.Clamp(outgoing ? key.OutWeight : key.InWeight, MinWeight, 1f)
                : CurveMath.DefaultWeight;

            var reach = weight * dt * (outgoing ? 1f : -1f);
            var slope = outgoing ? key.OutTangent : key.InTangent;

            world = new Vector2(key.Time + reach, key.Value + slope * reach);
            return true;
        }

        private void DragTangent(int index, bool outgoing, Vector2 world)
        {
            if (index < 0 || index >= _keys.Count) return;

            var neighbourIndex = outgoing ? index + 1 : index - 1;
            if (neighbourIndex < 0 || neighbourIndex >= _keys.Count) return;

            var key = _keys[index];
            var dt = Mathf.Abs(_keys[neighbourIndex].Time - key.Time);
            if (dt <= 0f) return;

            var deltaTime = world.x - key.Time;
            var deltaValue = world.y - key.Value;

            // A handle may not cross its own key onto the other side: past that it implies the same
            // slope mirrored, and it would visually swap places with its sibling.
            if (outgoing ? deltaTime < MinDragTime : deltaTime > -MinDragTime) return;

            var slope = Mathf.Clamp(deltaValue / deltaTime,
                ValueRules.MinFloatValue, ValueRules.MaxFloatValue);

            if (key.BrokenTangents)
            {
                if (outgoing) key.OutTangent = slope;
                else key.InTangent = slope;
            }
            else
            {
                key.InTangent = slope;
                key.OutTangent = slope;
            }

            // The reach is only an authored number on a WEIGHTED side. Elsewhere it is fixed at one
            // third by definition, so a horizontal drag there changes the angle and nothing else.
            var side = outgoing ? CurveWeightedMode.Out : CurveWeightedMode.In;
            if ((key.WeightedMode & side) != 0)
            {
                var weight = Mathf.Clamp(Mathf.Abs(deltaTime) / dt, MinWeight, 1f);
                if (outgoing) key.OutWeight = weight;
                else key.InWeight = weight;
            }

            RecalculateValueRange();
            _changed.OnNext(Unit.Default);
            MarkDirtyRepaint();
        }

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

        // TANGENT HANDLES ARE TESTED FIRST, and only the selected key has any. They sit within a
        // third of a segment of their own key, so where the curve is dense a handle and a
        // neighbouring key overlap - and the one the author is reaching for is the handle they can
        // currently see, which is the selected key's.
        private void OnPointerDown(PointerDownEvent evt)
        {
            var local = (Vector2)evt.localPosition;

            if (TryGrabTangent(evt, local, true)) return;
            if (TryGrabTangent(evt, local, false)) return;

            for (var i = 0; i < _keys.Count; i++)
            {
                var screen = WorldToLocal(_keys[i].Time, _keys[i].Value);
                if (Vector2.Distance(screen, local) > _settings.Curves.PointHandleRadius + HitSlopPx) continue;

                SetSelected(i);
                _draggedIndex = i;
                _draggedHandle = Handle.Key;
                this.CapturePointer(evt.pointerId);
                evt.StopPropagation();
                MarkDirtyRepaint();
                return;
            }

            SetSelected(-1);
            MarkDirtyRepaint();
        }

        private bool TryGrabTangent(PointerDownEvent evt, Vector2 local, bool outgoing)
        {
            if (_selectedIndex < 0) return false;
            if (!TryGetTangentHandle(_selectedIndex, outgoing, out var world)) return false;

            var screen = WorldToLocal(world.x, world.y);
            var radius = _settings.Curves.PointHandleRadius * TangentHandleScale + HitSlopPx;
            if (Vector2.Distance(screen, local) > radius) return false;

            _draggedIndex = _selectedIndex;
            _draggedHandle = outgoing ? Handle.TangentOut : Handle.TangentIn;
            this.CapturePointer(evt.pointerId);
            evt.StopPropagation();
            MarkDirtyRepaint();
            return true;
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_draggedIndex < 0) return;
            if (!this.HasPointerCapture(evt.pointerId)) return;

            var world = LocalToWorld((Vector2)evt.localPosition);
            switch (_draggedHandle)
            {
                case Handle.Key:
                    MoveKey(_draggedIndex, world.x, world.y);
                    break;
                case Handle.TangentOut:
                    DragTangent(_draggedIndex, true, world);
                    break;
                case Handle.TangentIn:
                    DragTangent(_draggedIndex, false, world);
                    break;
            }
            evt.StopPropagation();
        }
        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_draggedIndex < 0) return;
            _draggedIndex = -1;
            _draggedHandle = Handle.None;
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

            DrawTangents(painter);

            for (var i = 0; i < _keys.Count; i++)
                DrawHandle(painter, WorldToLocal(_keys[i].Time, _keys[i].Value), i == _selectedIndex);
        }

        // Only the selected key has them, and they are drawn UNDER the key handles so a handle is
        // never hidden by the stem reaching out of it.
        private void DrawTangents(Painter2D painter)
        {
            if (_selectedIndex < 0) return;

            var origin = WorldToLocal(_keys[_selectedIndex].Time, _keys[_selectedIndex].Value);
            DrawTangent(painter, origin, true);
            DrawTangent(painter, origin, false);
        }

        private void DrawTangent(Painter2D painter, Vector2 origin, bool outgoing)
        {
            if (!TryGetTangentHandle(_selectedIndex, outgoing, out var world)) return;

            var p = WorldToLocal(world.x, world.y);

            painter.strokeColor = _settings.ShapeEditor.DimColor;
            painter.lineWidth = 1f;
            painter.BeginPath();
            painter.MoveTo(origin);
            painter.LineTo(p);
            painter.Stroke();

            // A SQUARE, where a key is a diamond. The two are the same size class and sit on the
            // same line, so shape is the only thing left to tell them apart once the curve is dense.
            var r = _settings.Curves.PointHandleRadius * TangentHandleScale;
            painter.fillColor = _settings.Curves.PointColor;
            painter.BeginPath();
            painter.MoveTo(new Vector2(p.x - r, p.y - r));
            painter.LineTo(new Vector2(p.x + r, p.y - r));
            painter.LineTo(new Vector2(p.x + r, p.y + r));
            painter.LineTo(new Vector2(p.x - r, p.y + r));
            painter.ClosePath();
            painter.Fill();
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
