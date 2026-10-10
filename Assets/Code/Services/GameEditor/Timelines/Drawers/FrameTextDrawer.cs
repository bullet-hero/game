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
    /// <summary> Frame number labels on the horizontal ruler, virtualized (only labels in the viewport plus
    /// overscan are alive). Step and range come from the TimelineRulerMath FrameLinesDrawer shares. Labels
    /// live in their own layer (CreateHorizontalLayer) so later drawers, such as the arrow handle, stay on
    /// top as the pool grows. </summary>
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
            _textCache = new(); // int.ToString() cache - zero allocations when scrolling back and forth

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

        // Never drawn or rented: MeasureTextSize needs a live TextElement with the template's font. The
        // reserve is the first and last numbers' real width, not half a slot.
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

            // Bars are unevenly spaced (tempo map), so they answer with a LIST; a stretch the map does not
            // cover falls through to the plain time ruler below.
            var withBeat = false;
            var useBars = format == TimelineTimeFormat.BarsBeats && _bars != null
                                                                 && _bars.TryCollect(first, last,
                                                                     _config.minLabelSpacingPx / frameWidth,
                                                                     _barLabels, out withBeat);

            // Sized to its slot (gap to the neighbour minus a gutter) so the template's best-fit has a width
            // to work against: an auto width never shrinks the font, and five-digit numbers overlapped on a
            // 10k-frame level. Sized here because only the drawer knows the step and frameWidth.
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

            // 1) return to pool - everything that left the viewport or doesn't match the new grid step (zoom)
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var frame in _releaseBuffer)
            {
                _pool.Release(_active[frame]);
                _active.Remove(frame);
            }

            // "frame" is REAL (TryGetVisibleRange snaps in real-frame space); only the position shifts by
            // +startPad.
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

                // Over the CELL, not the tick: the tick is where the frame begins and the number names the
                // cell to its right, so it is centred on the cell's middle, half a frame along.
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
                // A guard: TimelineRulerMath.MarkFrame lifts every grid mark onto a real frame, and only the
                // bar collector can hand over one below the origin, which the formatter asserts on; it is
                // spelled plain.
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

            // Into our OWN layer - EXACTLY ONCE. Thereafter only style.translate.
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

            /// <summary> Minimum distance between labels in px - the adaptive step is calculated from it. </summary>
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