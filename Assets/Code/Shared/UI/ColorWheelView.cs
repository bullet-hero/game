using System;
using BH.Shared.Extensions;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Shared.UI
{
    /// <summary>
    /// Standalone HSV color wheel - same "hue ring + saturation/value square" layout as Unity
    /// Editor's own color picker, but inline (not modal). Direct replacement for a plain
    /// Vector3Field/Vector4Field: R/G/B (and Alpha, when includeAlpha is true) are edited via
    /// Sliders bundled inside this same view, always kept in sync with the wheel/ring.
    /// Both the ring and the square are rendered as a single vertex-colored mesh
    /// (MeshGenerationContext.Allocate) rather than Painter2D fills - Painter2D has no gradient
    /// fill, and rasterizing the gradient as many independently-filled wedges/cells (the first cut
    /// of this view) leaves visible seams where each shape's own anti-aliased edge doesn't blend
    /// with its neighbor's. A single mesh with shared vertices between adjacent cells/wedges has no
    /// such seam - the GPU interpolates one continuous surface. Only the two pointer indicators
    /// still use Painter2D (plain stroked circles, no gradient involved there).
    /// The ring's pointer is always a white circle outline; the square's pointer switches
    /// white/black at Value == 0.5 so it stays visible on both dark and light picks.
    /// Emits a single ColorChanged(Color) on every wheel drag or R/G/B/Alpha slider edit -
    /// Color3ValueView ignores .a (includeAlpha:false keeps it pinned to 1), Color4ValueView uses
    /// the full RGBA.
    ///
    /// Two constructors, two ways of getting the "wheel-canvas"/"wheel-r/g/b/a" markup this class
    /// wires behavior onto: the (VisualTreeAsset, bool) ctor clones its own template into itself
    /// (Color3ValueView/Color4ValueView's usage - this instance IS the on-screen element, gets
    /// Add()ed by the caller); the (VisualElement, bool) ctor instead binds onto markup that's
    /// already elsewhere in the tree (e.g. ThemeEditorView's `theme-editor-wheel-container`, which
    /// gets its content from a UXML &lt;ui:Instance template="ColorWheelView"&gt; rather than a
    /// runtime CloneTree) - in that mode this instance is a pure behavior controller and is never
    /// itself added anywhere.
    /// </summary>
    public class ColorWheelView : VisualElement, IDisposable
    {
        private const float RingThickness = 20f;
        private const int RingSegments = 96;
        private const int SquareGridSize = 24;
        private const float PointerRadius = 6f;
        private const int PointerSegments = 16;
        private const float PointerStrokeWidth = 2f;

        private enum DragMode
        {
            None,
            Ring,
            Square
        }

        private readonly bool _includeAlpha;
        private VisualElement _root;
        private VisualElement _canvas;
        private Slider _rSlider;
        private Slider _gSlider;
        private Slider _bSlider;

        private Slider _alphaSlider;

        // A DRAG IS ONE EDIT, NOT SIXTY. ColorChanged fires on every pointer move and every slider
        // tick, which is what a live preview wants and exactly what an UNDO STEP must not be: one
        // pass around the hue ring used to leave a step in the history per frame it was dragged
        // through, burying whatever the author did before it. ColorCommitted carries the same value
        // once the author has stopped - so a consumer that PREVIEWS subscribes to the first and a
        // consumer that turns a change into an operation subscribes to the second.
        //
        // "Stopped" is a release where there is one and a settle everywhere else: the wheel has a
        // pointer-up to hang it on, the R/G/B/Alpha sliders have no release of their own that
        // reaches here, so a change reschedules a short timer and the last one through fires it.
        // The timer lives on the ROOT element rather than on this instance, because in the
        // bind-to-existing-markup mode this instance is never in the visual tree at all and its own
        // scheduler would never tick.
        private const long CommitSettleMs = 250;

        private readonly CompositeDisposable _disposables = new(4);
        private readonly Subject<Color> _colorChanged = new();
        public IObservable<Color> ColorChanged => _colorChanged;

        private readonly Subject<Color> _colorCommitted = new();
        public IObservable<Color> ColorCommitted => _colorCommitted;

        private IVisualElementScheduledItem _commitSchedule;
        private bool _commitPending;

        private DragMode _dragMode = DragMode.None;
        private float _hue;
        private float _saturation;
        private float _value = 1f;
        private float _alpha = 1f;
        private bool _alphaLocked;
        private float _alphaBeforeLock = 1f;
        private bool _updatingSliders;

        public ColorWheelView(VisualTreeAsset template, bool includeAlpha)
        {
            _includeAlpha = includeAlpha;
            if (template != null) template.CloneTree(this);
            Bind(this);
        }

        /// <summary> Binds to markup that already exists elsewhere in the tree - e.g. a UXML
        /// &lt;ui:Instance template="ColorWheelView"&gt; of this view's own template, cloned directly
        /// into some other view's layout - instead of cloning a fresh copy into itself. This instance
        /// is a pure behavior controller in that case (drag/mesh/slider-sync wiring only) and is never
        /// itself added to the visual tree; `root` (or one of its descendants) is what's actually
        /// on-screen. </summary>
        public ColorWheelView(VisualElement root, bool includeAlpha)
        {
            _includeAlpha = includeAlpha;
            Bind(root);
        }

        private void Bind(VisualElement root)
        {
            _root = root;
            _canvas = root.Q<VisualElement>("wheel-canvas");
            _rSlider = root.Q<Slider>("wheel-r");
            _gSlider = root.Q<Slider>("wheel-g");
            _bSlider = root.Q<Slider>("wheel-b");
            _alphaSlider = root.Q<Slider>("wheel-a");

            _canvas.pickingMode = PickingMode.Position;
            _canvas.generateVisualContent += OnGenerateVisualContent;
            _canvas.RegisterCallback<PointerDownEvent>(OnPointerDown);
            _canvas.RegisterCallback<PointerMoveEvent>(OnPointerMove);
            _canvas.RegisterCallback<PointerUpEvent>(OnPointerUp);

            _rSlider.SubscribeCallbackValue(OnRgbSliderChanged).AddTo(_disposables);
            _gSlider.SubscribeCallbackValue(OnRgbSliderChanged).AddTo(_disposables);
            _bSlider.SubscribeCallbackValue(OnRgbSliderChanged).AddTo(_disposables);

            var alphaRow = root.Q<VisualElement>("a");
            if (alphaRow != null) alphaRow.style.display = _includeAlpha ? DisplayStyle.Flex : DisplayStyle.None;

            if (_alphaSlider != null)
                _alphaSlider.SubscribeCallbackValue(OnAlphaChanged).AddTo(_disposables);

            UpdateSlidersFromHsv();
        }

        /// <summary> Enables/disables the actual bound markup (`_root` - `this` itself in the
        /// clone-template constructor, or the external root passed to the bind constructor). Named
        /// distinctly from VisualElement.SetEnabled (not overridden - that method isn't virtual)
        /// since in bind mode `this` is never added to the visual tree, so the inherited SetEnabled
        /// would silently do nothing there. </summary>
        // Dimmed rather than disabled: the wheel has no way to draw "several colours at once", but
        // it must stay grabbable - the first drag is what commits one absolute colour to every
        // target, which is the only way out of a mixed state.
        public void SetMixed(bool mixed) => _root.EnableInClassList("mixed-value", mixed); // MixedValueUI.Set's rule

        public void SetWheelEnabled(bool enabled) => _root.SetEnabled(enabled);

        /// <summary> Locks the alpha row at 1 without forgetting the alpha: <see cref="CurrentColor"/>
        /// reads alpha 1 while locked, and the value set before locking comes back on unlock. </summary>
        public void SetAlphaLocked(bool locked)
        {
            if (_alphaLocked == locked) return;
            _alphaLocked = locked;

            if (locked)
            {
                _alphaBeforeLock = _alpha;
                _alpha = 1f;
            }
            else _alpha = _alphaBeforeLock;

            UpdateSlidersFromHsv();
            _alphaSlider?.SetEnabled(!locked);
        }

        /// <summary> Syncs the wheel/sliders from an external color change without notifying. </summary>
        public void SetColor(Color color)
        {
            Color.RGBToHSV(color, out _hue, out _saturation, out _value);
            var alpha = _includeAlpha ? color.a : 1f;
            if (_alphaLocked) _alphaBeforeLock = alpha;
            else _alpha = alpha;
            UpdateSlidersFromHsv();
            _canvas.MarkDirtyRepaint();
        }

        public Color CurrentColor
        {
            get
            {
                var c = Color.HSVToRGB(_hue, _saturation, _value);
                c.a = _includeAlpha ? _alpha : 1f;
                return c;
            }
        }

        private void UpdateSlidersFromHsv()
        {
            _updatingSliders = true;
            var c = Color.HSVToRGB(_hue, _saturation, _value);
            _rSlider.SetValueWithoutNotify(c.r);
            _gSlider.SetValueWithoutNotify(c.g);
            _bSlider.SetValueWithoutNotify(c.b);
            _alphaSlider?.SetValueWithoutNotify(_alpha);
            _updatingSliders = false;
        }

        private void OnRgbSliderChanged(ChangeEvent<float> evt)
        {
            if (_updatingSliders) return;

            var color = new Color(_rSlider.value, _gSlider.value, _bSlider.value);
            Color.RGBToHSV(color, out _hue, out _saturation, out _value);
            _canvas.MarkDirtyRepaint();
            Emit();
        }

        private void OnAlphaChanged(ChangeEvent<float> evt)
        {
            if (_updatingSliders) return;

            _alpha = Mathf.Clamp01(_alphaSlider.value);
            Emit();
        }

        // The live value always; the committed one once the author stops. See CommitSettleMs.
        //
        // A DRAG SCHEDULES NOTHING - its release is what commits, so one pass around the ring is
        // exactly one step however long the author lingers mid-way. The settle is for the sliders,
        // which never reach OnPointerUp here.
        private void Emit()
        {
            _colorChanged.OnNext(CurrentColor);
            if (_dragMode != DragMode.None) return;

            if (_commitSchedule == null && _root != null)
            {
                // Created paused: schedule.Execute(Action) arms the item immediately, which
                // would commit on the next frame instead of after the settle.
                _commitSchedule = _root.schedule.Execute(Commit);
                _commitSchedule.Pause();
            }

            _commitPending = true;
            _commitSchedule?.ExecuteLater(CommitSettleMs);
        }

        // Paused first: a scheduled item is re-armed by ExecuteLater, and committing twice for one
        // gesture is the whole thing this exists to avoid.
        private void Commit()
        {
            _commitPending = false;
            _commitSchedule?.Pause();
            _colorCommitted.OnNext(CurrentColor);
        }

        /// <summary> Commits a slider edit still waiting out its settle, now. A host that hides this wheel
        /// calls it first: a detached subtree's scheduler is paused, so the settle would otherwise fire on
        /// the next open - after the host has rebound the wheel to another value. </summary>
        public void FlushPendingCommit()
        {
            if (_commitPending) Commit();
        }

        // ==================== Input ====================

        private void OnPointerDown(PointerDownEvent evt)
        {
            var size = _canvas.contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return;

            var center = size * 0.5f;
            var outerRadius = Mathf.Min(size.x, size.y) * 0.5f;
            var innerRadius = outerRadius - RingThickness;
            if (innerRadius <= 0f) return;

            var d = (Vector2)evt.localPosition - center;
            var dist = d.magnitude;

            if (dist >= innerRadius && dist <= outerRadius)
            {
                _dragMode = DragMode.Ring;
                UpdateHueFromPoint(d);
            }
            else
            {
                var squareHalf = innerRadius / Mathf.Sqrt(2f);
                if (Mathf.Abs(d.x) > squareHalf || Mathf.Abs(d.y) > squareHalf) return;

                _dragMode = DragMode.Square;
                UpdateSvFromPoint(d, squareHalf);
            }

            _canvas.CapturePointer(evt.pointerId);
            evt.StopPropagation();
            UpdateSlidersFromHsv();
            _canvas.MarkDirtyRepaint();
            Emit();
        }

        private void OnPointerMove(PointerMoveEvent evt)
        {
            if (_dragMode == DragMode.None) return;
            if (!_canvas.HasPointerCapture(evt.pointerId)) return;

            var size = _canvas.contentRect.size;
            var center = size * 0.5f;
            var outerRadius = Mathf.Min(size.x, size.y) * 0.5f;
            var innerRadius = outerRadius - RingThickness;
            var d = (Vector2)evt.localPosition - center;

            switch (_dragMode)
            {
                case DragMode.Ring:
                    UpdateHueFromPoint(d);
                    break;
                case DragMode.Square:
                    UpdateSvFromPoint(d, innerRadius / Mathf.Sqrt(2f));
                    break;
            }

            UpdateSlidersFromHsv();
            _canvas.MarkDirtyRepaint();
            Emit();
            evt.StopPropagation();
        }

        // THE RELEASE IS THE COMMIT, without waiting out the settle: the author has finished, and a
        // quarter of a second of nothing happening afterwards reads as the edit not having landed.
        private void OnPointerUp(PointerUpEvent evt)
        {
            if (_dragMode == DragMode.None) return;
            _dragMode = DragMode.None;
            _canvas.ReleasePointer(evt.pointerId);
            evt.StopPropagation();
            Commit();
        }

        private void UpdateHueFromPoint(Vector2 d)
        {
            var angle = Mathf.Atan2(d.y, d.x);
            if (angle < 0f) angle += Mathf.PI * 2f;
            _hue = angle / (Mathf.PI * 2f);
        }

        private void UpdateSvFromPoint(Vector2 d, float squareHalf)
        {
            if (squareHalf <= 0f) return;
            _saturation = Mathf.Clamp01((d.x + squareHalf) / (squareHalf * 2f));
            _value = Mathf.Clamp01(1f - (d.y + squareHalf) / (squareHalf * 2f));
        }

        // ==================== Draw ====================

        private void OnGenerateVisualContent(MeshGenerationContext ctx)
        {
            var size = _canvas.contentRect.size;
            if (size.x <= 0f || size.y <= 0f) return;

            var center = size * 0.5f;
            var outerRadius = Mathf.Min(size.x, size.y) * 0.5f;
            var innerRadius = outerRadius - RingThickness;
            if (innerRadius <= 0f) return;

            var squareHalf = innerRadius / Mathf.Sqrt(2f);

            DrawHueRingMesh(ctx, center, innerRadius, outerRadius);
            DrawSvSquareMesh(ctx, center, squareHalf);

            var painter = ctx.painter2D;
            DrawRingPointer(painter, center, innerRadius, outerRadius);
            DrawSquarePointer(painter, center, squareHalf);
        }

        // Ring as one triangle-strip mesh, inner/outer vertex per angular sample, colors shared at
        // the seam between adjacent wedges - no gap for anti-aliasing to disagree across.
        private static void DrawHueRingMesh(MeshGenerationContext ctx, Vector2 center, float innerRadius,
            float outerRadius)
        {
            var sampleCount = RingSegments + 1; // +1 to close the loop (last sample == first angle)
            var vertexCount = sampleCount * 2;
            var indexCount = RingSegments * 6;

            var mesh = ctx.Allocate(vertexCount, indexCount);
            var vertices = new Vertex[vertexCount];
            var indices = new ushort[indexCount];

            for (var i = 0; i < sampleCount; i++)
            {
                var t = i / (float)RingSegments * Mathf.PI * 2f;
                var hue = i / (float)RingSegments;
                var dir = new Vector2(Mathf.Cos(t), Mathf.Sin(t));
                var color = (Color32)Color.HSVToRGB(hue, 1f, 1f);

                var innerPos = center + dir * innerRadius;
                var outerPos = center + dir * outerRadius;

                vertices[i * 2].position = new Vector3(innerPos.x, innerPos.y, Vertex.nearZ);
                vertices[i * 2].tint = color;
                vertices[i * 2 + 1].position = new Vector3(outerPos.x, outerPos.y, Vertex.nearZ);
                vertices[i * 2 + 1].tint = color;
            }

            for (var i = 0; i < RingSegments; i++)
            {
                var i0 = (ushort)(i * 2);
                var i1 = (ushort)(i * 2 + 1);
                var i2 = (ushort)((i + 1) * 2 + 1);
                var i3 = (ushort)((i + 1) * 2);

                var b = i * 6;
                indices[b] = i0;
                indices[b + 1] = i1;
                indices[b + 2] = i2;
                indices[b + 3] = i0;
                indices[b + 4] = i2;
                indices[b + 5] = i3;
            }

            mesh.SetAllVertices(vertices);
            mesh.SetAllIndices(indices);
        }

        // SV square as one grid mesh (SquareGridSize x SquareGridSize cells, shared vertices) -
        // every vertex gets the exact HSVToRGB(hue,s,v) color for its own corner, so adjacent
        // cells blend continuously instead of showing flat-cell banding or fill-seam artifacts.
        private void DrawSvSquareMesh(MeshGenerationContext ctx, Vector2 center, float squareHalf)
        {
            const int n = SquareGridSize;
            const int rowVerts = n + 1;
            var vertexCount = rowVerts * rowVerts;
            var indexCount = n * n * 6;

            var mesh = ctx.Allocate(vertexCount, indexCount);
            var vertices = new Vertex[vertexCount];
            var indices = new ushort[indexCount];

            var origin = center - new Vector2(squareHalf, squareHalf);
            var cell = squareHalf * 2f / n;

            for (var y = 0; y < rowVerts; y++)
            {
                var v = 1f - y / (float)n;
                for (var x = 0; x < rowVerts; x++)
                {
                    var s = x / (float)n;
                    var idx = y * rowVerts + x;
                    var pos = origin + new Vector2(x * cell, y * cell);

                    vertices[idx].position = new Vector3(pos.x, pos.y, Vertex.nearZ);
                    vertices[idx].tint = (Color32)Color.HSVToRGB(_hue, s, v);
                }
            }

            var k = 0;
            for (var y = 0; y < n; y++)
            {
                for (var x = 0; x < n; x++)
                {
                    var i0 = (ushort)(y * rowVerts + x);
                    var i1 = (ushort)(y * rowVerts + x + 1);
                    var i2 = (ushort)((y + 1) * rowVerts + x + 1);
                    var i3 = (ushort)((y + 1) * rowVerts + x);

                    indices[k++] = i0;
                    indices[k++] = i1;
                    indices[k++] = i2;
                    indices[k++] = i0;
                    indices[k++] = i2;
                    indices[k++] = i3;
                }
            }

            mesh.SetAllVertices(vertices);
            mesh.SetAllIndices(indices);
        }

        private void DrawRingPointer(Painter2D painter, Vector2 center, float innerRadius, float outerRadius)
        {
            var angle = _hue * Mathf.PI * 2f;
            var radius = (innerRadius + outerRadius) * 0.5f;
            var p = center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
            DrawPointerCircle(painter, p, Color.white);
        }

        private void DrawSquarePointer(Painter2D painter, Vector2 center, float squareHalf)
        {
            var origin = center - new Vector2(squareHalf, squareHalf);
            var p = origin + new Vector2(_saturation * squareHalf * 2f, (1f - _value) * squareHalf * 2f);
            var pointerColor = _value < 0.5f ? Color.white : Color.black;
            DrawPointerCircle(painter, p, pointerColor);
        }

        private static void DrawPointerCircle(Painter2D painter, Vector2 p, Color strokeColor)
        {
            painter.strokeColor = strokeColor;
            painter.lineWidth = PointerStrokeWidth;
            painter.BeginPath();
            for (var i = 0; i <= PointerSegments; i++)
            {
                var t = i / (float)PointerSegments * Mathf.PI * 2f;
                var point = p + new Vector2(Mathf.Cos(t), Mathf.Sin(t)) * PointerRadius;
                if (i == 0) painter.MoveTo(point);
                else painter.LineTo(point);
            }

            painter.Stroke();
        }

        public void Dispose()
        {
            _commitSchedule?.Pause();
            _commitSchedule = null;
            _commitPending = false;
            _disposables.Dispose();
            _colorChanged.Dispose();
            _colorCommitted.Dispose();
        }
    }
}