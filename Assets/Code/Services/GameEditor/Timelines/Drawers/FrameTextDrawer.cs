using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.UIElements;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary>
    /// Draws frame number labels on the horizontal ruler (containerHorizontal).
    ///
    /// Virtualization: only Labels within the viewport (+ overscan) are alive, the rest
    /// are hidden in the pool. Label step is adaptive — 1/2/5 × 10^k — so at any zoom,
    /// labels don't overlap, and the number of visible Labels is always
    /// ~ViewportWidth / MinLabelSpacingPx (a couple of dozen), regardless of the timeline length.
    ///
    /// Step and range are calculated using the shared TimelineRulerMath — the same values
    /// are used by FrameLinesDrawer, so grid lines match labels by construction.
    ///
    /// Labels live in their own layer (CreateHorizontalLayer) rather than being added
    /// directly to the container — this guarantees any later drawer registered above
    /// this one (e.g. TimeArrowDrawer's handle) stays on top even as this pool lazily
    /// grows during scroll (see BaseTimelineView.CreateContentLayer for the full reasoning).
    /// </summary>
    public sealed class FrameTextDrawer : ITimelineDrawer
    {
        private Config _config;

        private readonly ITimelineTimeFormatSource _timeFormat;
        private readonly TimelineBarIndex _bars;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<Label> _pool;

        private readonly Dictionary<int, Label> _active = new(); // frame -> living Label
        private readonly HashSet<int> _needed = new(); // frames needed in the current Draw
        private readonly List<int> _releaseBuffer = new(); // cannot mutate _active inside a foreach over it

        private readonly Dictionary<int, string>
            _textCache = new(); // int.ToString() cache — zero allocations when scrolling back and forth

        private readonly List<BarLabel> _barLabels = new(); // one redraw's bar labels, reused

        // What _textCache was filled against. A format, a framerate or a step that moved makes every
        // cached string wrong rather than merely stale - "0:21" and "0:21:15" address the same frame.
        private TimelineTimeFormat _cachedFormat;
        private int _cachedFramerate;
        private int _cachedStep;

        public FrameTextDrawer(Config config, ITimelineTimeFormatSource timeFormat = null,
            TimelineBarIndex bars = null)
        {
            _config = config;
            _timeFormat = timeFormat;
            _bars = bars;
        }

        public FrameTextDrawer(VisualTreeAsset template, ITimelineTimeFormatSource timeFormat = null,
            TimelineBarIndex bars = null)
        {
            _config = new Config(template);
            _timeFormat = timeFormat;
            _bars = bars;
        }

        // Never drawn and never rented: MeasureTextSize needs a live TextElement carrying the
        // template's own font, and the pooled labels are all busy being labels. How wide the first
        // and last numbers actually are is what decides the reserve, and half a SLOT - which is what
        // stood here - over-reserves by however much the slot exceeds the text.
        private Label _measure;

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateHorizontalLayer("timeline-frame-text-layer");
            _pool = new TimelineElementPool<Label>(CreateLabel, _config.warmupCount);

            _measure = CreateLabel();
            _measure.style.visibility = new StyleEnum<Visibility>(Visibility.Hidden);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var startPad = _view.ContentOffsetFrames;
            var format = _timeFormat?.Format ?? TimelineTimeFormat.Frames;
            var framerate = _timeFormat?.Framerate ?? TimelineTimeFormatBinding.FallbackFramerate;

            if (!TimelineRulerMath.TryGetRuler(in context, _config.pixelsPerFrame,
                    _config.minLabelSpacingPx, _config.minLabelSpacingPx, _config.overscanPx, startPad,
                    format, framerate, out var ruler))
                return;

            var frameWidth = ruler.FrameWidth;
            var step = ruler.MajorStep;
            var first = ruler.FirstFrame(step);
            var last = ruler.LastFrame;

            // Bars are resolved against the tempo map and are not evenly spaced, so they answer with a
            // LIST rather than with a step. A stretch the map does not cover collects nothing and falls
            // through to the plain time ruler below - which is what makes an unmapped intro readable
            // instead of empty.
            var withBeat = false;
            var useBars = format == TimelineTimeFormat.BarsBeats && _bars != null
                                                                 && _bars.TryCollect(first, last,
                                                                     _config.minLabelSpacingPx / frameWidth,
                                                                     _barLabels, out withBeat);

            // The label is sized to the slot it owns - the whole gap to its neighbour, minus a
            // gutter - and centred on its own tick. That width is what makes the template's
            // `-unity-text-auto-size: best-fit` do anything at all: with an auto width the Label
            // just grows to fit the text and the font never shrinks, which is why five-digit frame
            // numbers overlapped at 30px (Style.uss `.text1`) on a 10k-frame level. Sized here
            // rather than in USS because only the drawer knows the current step and frameWidth.
            var slotWidth = math.max(step * frameWidth - _config.labelGapPx, 1f);
            if (useBars) slotWidth = math.max(MeasureBarSlot(frameWidth) - _config.labelGapPx, 1f);

            ReserveEdges(in context, startPad, frameWidth, slotWidth, useBars, format, framerate, step);

            InvalidateTextCache(format, framerate, useBars ? BarCacheStep(withBeat) : step);

            _needed.Clear();
            if (useBars)
            {
                for (var i = 0; i < _barLabels.Count; i++)
                    _needed.Add(_barLabels[i].Frame);
            }
            else
            {
                for (var frame = first; frame <= last; frame += step)
                    _needed.Add(TimelineRulerMath.MarkFrame(frame));
            }

            // 1) return to pool — everything that left the viewport or doesn't match the new grid step (zoom)
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var frame in _releaseBuffer)
            {
                _pool.Release(_active[frame]);
                _active.Remove(frame);
            }

            // 2) rent missing ones, position all needed
            // "frame" here is REAL (TryGetVisibleRange already snaps in real-frame space) - the
            // label text needs no adjustment, only the rendered position shifts by +startPad into
            // content-local pixel space.
            foreach (var frame in _needed)
            {
                if (!_active.TryGetValue(frame, out var label))
                {
                    label = _pool.Rent();
                    label.text = useBars
                        ? GetBarText(frame, withBeat)
                        : GetFrameText(frame, format, framerate, step);
                    _active.Add(frame, label);
                }

                // OVER THE CELL, NOT OVER THE TICK. The tick is the boundary where the frame
                // BEGINS, and the number names the frame - the cell to the right of that boundary -
                // so it is centred on the cell's own middle, half a frame further along. Invisible
                // at a zoom where a frame is a pixel wide, and exactly right where it is not.
                label.style.width = slotWidth;
                label.style.translate = new Translate(
                    (frame + startPad) * frameWidth + frameWidth * 0.5f - slotWidth * 0.5f, 0f);
            }
        }

        // BOTH ENDS OVERHANG, and by different amounts: the first label's number is short and the
        // last one's is long. What each needs is half its own text minus whatever room its own pad
        // already provides, so a timeline whose pad is generous asks for nothing at all.
        private void ReserveEdges(in TimelineDrawContext context, int startPad, float frameWidth,
            float slotWidth, bool useBars, TimelineTimeFormat format, int framerate, int step)
        {
            // A bar ruler's marks are not on a step and its first/last label are not known here;
            // half a slot is the honest upper bound for it.
            if (useBars)
            {
                _view.SetEdgeReservePx(slotWidth * 0.5f, slotWidth * 0.5f);
                return;
            }

            var firstHalf = HalfTextWidth(GetFrameText(FrameRules.MinFrame, format, framerate, step), slotWidth);
            var lastHalf = HalfTextWidth(GetFrameText(context.LastFrame, format, framerate, step), slotWidth);

            var firstCentre = (FrameRules.MinFrame + startPad) * frameWidth + frameWidth * 0.5f;
            var lastCentre = (context.LastFrame + startPad) * frameWidth + frameWidth * 0.5f;

            _view.SetEdgeReservePx(
                math.max(firstHalf - firstCentre, 0f),
                math.max(lastHalf - (context.ContentSize.x - lastCentre), 0f));
        }

        private float HalfTextWidth(string text, float slotWidth)
        {
            if (string.IsNullOrEmpty(text)) return 0f;

            // The slot is the ceiling: `-unity-text-auto-size: best-fit` shrinks the glyphs to fit
            // it, so a number that measures wider than its slot is not drawn wider than its slot.
            var measured = _measure.MeasureTextSize(text, 0f, VisualElement.MeasureMode.Undefined,
                0f, VisualElement.MeasureMode.Undefined).x;
            return math.min(measured, slotWidth) * 0.5f;
        }

        public void Dispose()
        {
            // elements themselves live in the view hierarchy and will die with it
            _active.Clear();
            _textCache.Clear();
            _barLabels.Clear();
        }

        /// <summary> See ITimelineDrawer.ReleaseAll. </summary>
        public void ReleaseAll()
        {
            foreach (var kv in _active)
                _pool.Release(kv.Value);
            _active.Clear();
            _barLabels.Clear();
            _pool.DetachAllFree();
        }

        private string GetFrameText(int frame, TimelineTimeFormat format, int framerate, int step)
        {
            if (!_textCache.TryGetValue(frame, out var text))
            {
                // A guard rather than an ordinary path: TimelineRulerMath.MarkFrame already lifts
                // every grid mark onto a real frame, and only the bar collector can hand over
                // something else. The formatter asserts below the origin, so such a frame is
                // spelled as a plain number instead.
                text = frame < FrameRules.MinFrame
                    ? frame.ToString()
                    : TimeTextFormatter.Format(frame, framerate, format, step);
                _textCache.Add(frame, text);
            }

            return text;
        }

        private string GetBarText(int frame, bool withBeat)
        {
            if (_textCache.TryGetValue(frame, out var text)) return text;

            // The label list is short (a couple of dozen) and frame-ascending, so a scan is cheaper
            // than the dictionary a second index would cost.
            for (var i = 0; i < _barLabels.Count; i++)
            {
                if (_barLabels[i].Frame != frame) continue;

                text = TimeTextFormatter.FormatBars(_barLabels[i].Bar, _barLabels[i].Beat, withBeat);
                _textCache.Add(frame, text);
                return text;
            }

            return string.Empty;
        }

        /// <summary> Average on-screen distance between two bar labels - what a label's slot is
        /// sized to, since bars are not evenly spaced and have no step. </summary>
        private float MeasureBarSlot(float frameWidth)
        {
            if (_barLabels.Count < 2) return _config.minLabelSpacingPx;

            var span = _barLabels[_barLabels.Count - 1].Frame - _barLabels[0].Frame;
            return span * frameWidth / (_barLabels.Count - 1);
        }

        // The bar ruler has no step to key the cache on, but it has the one thing that changes a
        // label's TEXT: whether the beat number is printed. Two sentinels, so a zoom that crosses
        // that line clears the cache exactly as a changed step does.
        private static int BarCacheStep(bool withBeat) => withBeat ? -1 : -2;

        private void InvalidateTextCache(TimelineTimeFormat format, int framerate, int step)
        {
            if (_cachedFormat == format && _cachedFramerate == framerate && _cachedStep == step)
                return;

            _cachedFormat = format;
            _cachedFramerate = framerate;
            _cachedStep = step;
            _textCache.Clear();

            // Every living label was written against the old answer, so they are re-rented rather
            // than left showing it.
            foreach (var kv in _active)
                _pool.Release(kv.Value);
            _active.Clear();
        }

        private Label CreateLabel()
        {
            Label label = null;
            if (_config.template != null)
                label = _config.template.Instantiate().Q<Label>();
            label ??= new Label();

            label.pickingMode =
                PickingMode.Ignore; // don't intercept PointerDown/Move on ScrollView (otherwise drag will break)
            label.usageHints =
                UsageHints.DynamicTransform; // hint to renderer: element is frequently moved via transform
            label.style.position = new StyleEnum<Position>(Position.Absolute);

            // Into our OWN layer — EXACTLY ONCE. Thereafter only style.translate.
            _layer.Add(label);
            return label;
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Optional UXML template; expects a Label inside. null = plain new Label(). </summary>
            public VisualTreeAsset template;

            /// <summary> Width of one frame in pixels at Scale = 1. </summary>
            public float pixelsPerFrame;

            /// <summary> Minimum distance between labels in px — the adaptive step is calculated from it. </summary>
            public float minLabelSpacingPx;

            /// <summary> Gutter kept between two neighbouring labels in px; the rest of the step is
            /// the label's own width, which is what the template's best-fit shrinks the font to. </summary>
            public float labelGapPx;

            /// <summary> Overscan beyond viewport bounds, so labels don't appear exactly at the screen edge. </summary>
            public float overscanPx;

            /// <summary> Number of Labels to pre-create in the pool during initialization. </summary>
            public int warmupCount;

            public Config(VisualTreeAsset template)
            {
                this.template = template;
                pixelsPerFrame = 20f;
                minLabelSpacingPx = 60f;
                labelGapPx = 6f;
                overscanPx = 200f;
                warmupCount = 32;
            }

            public Config(VisualTreeAsset template, float pixelsPerFrame,
                float minLabelSpacingPx, float labelGapPx, float overscanPx, int warmupCount)
            {
                this.template = template;
                this.pixelsPerFrame = pixelsPerFrame;
                this.minLabelSpacingPx = minLabelSpacingPx;
                this.labelGapPx = labelGapPx;
                this.overscanPx = overscanPx;
                this.warmupCount = warmupCount;
            }

            public static Config Default => new()
            {
                template = null,
                pixelsPerFrame = 20f,
                minLabelSpacingPx = 60f,
                labelGapPx = 6f,
                overscanPx = 200f,
                warmupCount = 32,
            };
        }
    }
}