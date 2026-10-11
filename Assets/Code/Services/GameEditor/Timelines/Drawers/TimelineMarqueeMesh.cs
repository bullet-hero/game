using BH.Services.GameEditor.Models;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // One mesh: the box is axis-aligned, so a dash IS a rectangle and UI Toolkit has no dash pattern. Two
    // colours butted together (as MarchingLinesPool), softer than the world border's pair; the phase carries
    // ACROSS corners (Docs/Editor/TIMELINES.md, "The marquee box").

    /// <summary> The marquee box: an optional fill plus a marching dashed border in one mesh, in the
    /// content-pixel space of its layer; rebuilt per repaint (TimelineMarqueeDrawer drives the crawl).
    /// </summary>
    public sealed class TimelineMarqueeMesh : VisualElement
    {
        // Capped like the world border (SelectionBorderMath.MaxDashesPerStrip): over the cap the step grows
        // instead of the pattern turning illegible.
        private const int MaxDashesPerSide = 128;

        // One box cannot reach Allocate's 65535-vertex cap (four capped sides plus the fill): a single
        // allocation. The two spare dashes per side are DashLayout's offset-independent overshoot.
        private const int MaxQuads = (MaxDashesPerSide + 2) * 4 + 1;

        private Rect _box;
        private bool _visible;

        private float _thicknessPx = 1.5f;
        private float _stepPx = 6f;
        private float _phasePx;

        private Color _colorA = Color.white;
        private Color _colorB = Color.black;
        private Color _fill = Color.clear;

        public TimelineMarqueeMesh()
        {
            // The box is an overlay over the whole content and must never take a press: the gesture
            // drawing it lives on the ScrollView underneath, and a layer swallowing pointer events
            // would end the very drag that is painting it.
            pickingMode = PickingMode.Ignore;

            style.position = Position.Absolute;
            style.left = 0f;
            style.top = 0f;
            style.right = 0f;
            style.bottom = 0f;

            generateVisualContent += OnGenerateVisualContent;
        }

        /// <summary> Line weight, dash length and the two dash colours plus the fill (
        /// <see cref="Color.clear"/> draws no fill). Set once per gesture from the drawer's Config. </summary>
        public void SetStyle(float thicknessPx, float stepPx, Color colorA, Color colorB, Color fill)
        {
            _thicknessPx = math.max(thicknessPx, 1f);
            _stepPx = math.max(stepPx, 1f);
            _colorA = colorA;
            _colorB = colorB;
            _fill = fill;
        }

        /// <summary> Where the box is, in this layer's own content pixels. </summary>
        public void SetBox(in Rect box)
        {
            _box = box;
            _visible = box.width > 0f && box.height > 0f;
            MarkDirtyRepaint();
        }

        /// <summary> How far the dashes have crawled, in pixels along the perimeter. </summary>
        public void SetPhase(float phasePx)
        {
            _phasePx = phasePx;
            if (_visible) MarkDirtyRepaint();
        }

        /// <summary> Stops drawing until the next <see cref="SetBox"/>. </summary>
        public void Hide()
        {
            if (!_visible) return;
            _visible = false;
            MarkDirtyRepaint();
        }

        private void OnGenerateVisualContent(MeshGenerationContext context)
        {
            if (!_visible) return;

            var thickness = math.min(_thicknessPx, math.min(_box.width, _box.height) * 0.5f);
            if (thickness <= 0f) return;

            // The step is clamped against the LONGER side so both axes share one pattern; a per-side
            // step would make the dashes change length at every corner.
            var perimeterSide = math.max(_box.width, _box.height);
            var step = math.max(_stepPx, perimeterSide / MaxDashesPerSide);

            var writer = new QuadWriter(context, CountQuads(step));

            if (_fill.a > 0f) writer.Write(_box, _fill);

            // CLOCKWISE, AND EVERY SIDE IS INSET BY ITS OWN THICKNESS: a band drawn on the far edge
            // itself would hang a pixel and a half outside the cells the box covers, which is the
            // one thing the grid quantization exists to prevent.
            var inner = thickness;
            var travelled = 0f;
            travelled = WriteSide(ref writer, new float2(_box.xMin, _box.yMin),
                new float2(_box.xMax, _box.yMin), thickness, step, travelled, horizontal: true);
            travelled = WriteSide(ref writer, new float2(_box.xMax - inner, _box.yMin),
                new float2(_box.xMax - inner, _box.yMax), thickness, step, travelled, horizontal: false);
            travelled = WriteSide(ref writer, new float2(_box.xMax, _box.yMax - inner),
                new float2(_box.xMin, _box.yMax - inner), thickness, step, travelled, horizontal: true);
            WriteSide(ref writer, new float2(_box.xMin, _box.yMax),
                new float2(_box.xMin, _box.yMin), thickness, step, travelled, horizontal: false);
        }

        private int CountQuads(float step)
        {
            var horizontal = new DashLayout(new float2(_box.xMin, _box.yMin),
                new float2(_box.xMax, _box.yMin), step, 0f).Count;
            var vertical = new DashLayout(new float2(_box.xMin, _box.yMin),
                new float2(_box.xMin, _box.yMax), step, 0f).Count;
            var total = (horizontal + vertical) * 2 + (_fill.a > 0f ? 1 : 0);
            return math.min(total, MaxQuads);
        }

        // Returns the perimeter length consumed so the next side continues the same pattern; offset and
        // whole-cell count both come out of one travelled length, as in the world border's phase/offset
        // pair.
        private float WriteSide(ref QuadWriter writer, float2 from, float2 to, float thickness,
            float step, float travelled, bool horizontal)
        {
            var phase = _phasePx + travelled;
            var offset = phase - math.floor(phase / step) * step;
            var colorShift = (int)math.floor(phase / step);

            var layout = new DashLayout(from, to, step, offset);
            for (var i = 0; i < layout.Count; i++)
            {
                var (a, b) = layout.GetSpan(i);
                var color = ((i + colorShift) & 1) == 0 ? _colorA : _colorB;

                // min/max rather than b - a: two of the four sides run backwards, which is what
                // makes the dashes travel around the box instead of mirroring across it.
                var rect = horizontal
                    ? new Rect(math.min(a.x, b.x), a.y, math.abs(b.x - a.x), thickness)
                    : new Rect(a.x, math.min(a.y, b.y), thickness, math.abs(b.y - a.y));

                // A zero-length dash is written rather than skipped: the vertex block was sized
                // from the same count, and a skip would leave unused vertices behind.
                writer.Write(rect, color);
            }

            return travelled + math.length(to - from);
        }

        // The vertex budget has to be known before the first vertex is written (Allocate takes both
        // counts up front), so a quad that turns out degenerate is skipped rather than un-written -
        // an over-estimate costs a few unused vertices, an under-estimate would overflow the block.
        private struct QuadWriter
        {
            private readonly MeshWriteData _mesh;
            private readonly int _capacity;
            private int _written;

            public QuadWriter(MeshGenerationContext context, int capacity)
            {
                _capacity = math.max(capacity, 1);
                _mesh = context.Allocate(_capacity * 4, _capacity * 6);
                _written = 0;
            }

            public void Write(in Rect rect, Color color)
            {
                if (_written >= _capacity) return;

                var baseVertex = _written * 4;
                _mesh.SetNextVertex(Corner(rect.xMin, rect.yMin, color));
                _mesh.SetNextVertex(Corner(rect.xMax, rect.yMin, color));
                _mesh.SetNextVertex(Corner(rect.xMax, rect.yMax, color));
                _mesh.SetNextVertex(Corner(rect.xMin, rect.yMax, color));

                _mesh.SetNextIndex((ushort)(baseVertex + 0));
                _mesh.SetNextIndex((ushort)(baseVertex + 1));
                _mesh.SetNextIndex((ushort)(baseVertex + 2));
                _mesh.SetNextIndex((ushort)(baseVertex + 2));
                _mesh.SetNextIndex((ushort)(baseVertex + 3));
                _mesh.SetNextIndex((ushort)(baseVertex + 0));

                _written++;
            }

            private static Vertex Corner(float x, float y, Color color) => new()
            {
                position = new Vector3(x, y, Vertex.nearZ),
                tint = color,
            };
        }
    }
}
