using System;
using System.Collections.Generic;
using BH.SDK.Models.Enums.Settings;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using BH.SDK.Rules;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary> Vertical grid lines in the main container. Register FIRST: layer creation order is z-order,
    /// so lines stay behind items. Step and range come from the TimelineRulerMath FrameTextDrawer shares, so
    /// lines match labels by construction. </summary>
    public sealed class FrameLinesDrawer : ITimelineDrawer
    {
        private readonly Config _config;

        private readonly ITimelineTimeFormatSource _timeFormat;
        private readonly TimelineBarIndex _bars;

        private readonly List<BarLabel> _barLabels = new(); // one redraw's beat lines, reused

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<VisualElement> _pool;

        private readonly Dictionary<int, VisualElement> _active = new(); // frame -> living line
        private readonly HashSet<int> _needed = new();
        private readonly List<int> _releaseBuffer = new();

        private float _lastContentHeight = -1f; // we touch height only when it actually changes (invalidates layout)

        public FrameLinesDrawer(Config config, ITimelineTimeFormatSource timeFormat = null,
            TimelineBarIndex bars = null)
        {
            _config = config;
            _timeFormat = timeFormat;
            _bars = bars;
        }

        // The two boundary lines (level start and end) sit ON the cell edges and are dim on purpose. A
        // constant, not a Config field: that would be a ScriptableObject edit, the author's alone.
        private static readonly Color BoundsLineColor = new(0.72f, 0.24f, 0.26f, 0.45f);

        /// <summary> How much wider than a grid line a bounds line draws. </summary>
        private const float BoundsWidthScale = 1.5f;

        private VisualElement _startBound;
        private VisualElement _endBound;

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateContentLayer("timeline-frame-lines-layer");
            _pool = new TimelineElementPool<VisualElement>(CreateLine, _config.warmupCount);

            _startBound = CreateBoundsLine();
            _endBound = CreateBoundsLine();
        }

        public void Draw(in TimelineDrawContext context)
        {
            var startPad = _view.ContentOffsetFrames;
            var format = _timeFormat?.Format ?? TimelineTimeFormat.Frames;
            var framerate = _timeFormat?.Framerate ?? TimelineTimeFormatBinding.FallbackFramerate;

            if (!TimelineRulerMath.TryGetRuler(in context, _config.pixelsPerFrame,
                    _config.LabelSpacingPx, _config.minLineSpacingPx, _config.overscanPx, startPad,
                    format, framerate, out var ruler))
                return;

            var frameWidth = ruler.FrameWidth;
            var step = ruler.MinorStep;
            var first = ruler.FirstFrame(step);
            var last = ruler.LastFrame;

            // Bars are not evenly spaced, so the lines under them come out of the same collection the
            // labels do rather than out of a step - see FrameTextDrawer. The spacing asked for is the
            // LINE one, so a bar ruler still gets its beats drawn under its bar labels.
            var useBars = format == TimelineTimeFormat.BarsBeats && _bars != null
                                                                 && _bars.TryCollect(first, last,
                                                                     _config.minLineSpacingPx / frameWidth,
                                                                     _barLabels, out _);

            var contentHeight = context.ContentSize.y;
            var heightChanged = !Mathf.Approximately(contentHeight, _lastContentHeight);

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

            // 1) return to pool everything that left the viewport or doesn't match the new grid step (zoom)
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var frame in _releaseBuffer)
            {
                _pool.Release(_active[frame]);
                _active.Remove(frame);
            }

            // 2) rent missing + positioning
            foreach (var frame in _needed)
            {
                var isNew = !_active.TryGetValue(frame, out var line);
                if (isNew)
                {
                    line = _pool.Rent();
                    _active.Add(frame, line);
                }

                // frame is REAL (TryGetVisibleRange already snaps in real-frame space) - +startPad
                // shifts into content-local pixel space for rendering.
                line.style.translate = new Translate((frame + startPad) * frameWidth, 0f);

                // height = full content height; changes only on zoom/resize - we touch it then
                if (isNew || heightChanged)
                    line.style.height = contentHeight;
            }

            DrawBounds(in context, startPad, frameWidth, contentHeight);

            _lastContentHeight = contentHeight;
        }

        // Both edges of the level in one place: the first cell's leading edge, which is where the
        // timeline starts, and the last cell's TRAILING edge, which is one frame past the last
        // frame - the end boundary, not a frame (see FrameRules.EndBoundaryOf).
        private void DrawBounds(in TimelineDrawContext context, int startPad, float frameWidth,
            float contentHeight)
        {
            PlaceBound(_startBound, (FrameRules.MinFrame + startPad) * frameWidth, contentHeight);
            PlaceBound(_endBound, (context.LastFrame + 1 + startPad) * frameWidth, contentHeight);
        }

        private void PlaceBound(VisualElement line, float x, float contentHeight)
        {
            line.style.translate = new Translate(x - _config.lineWidthPx * BoundsWidthScale * 0.5f, 0f);
            line.style.height = contentHeight;
        }

        private VisualElement CreateBoundsLine()
        {
            var line = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                usageHints = UsageHints.DynamicTransform,
            };
            line.style.position = new StyleEnum<Position>(Position.Absolute);
            line.style.width = _config.lineWidthPx * BoundsWidthScale;
            line.style.backgroundColor = BoundsLineColor;

            _layer.Add(line);
            return line;
        }

        public void Dispose()
        {
            _active.Clear();
        }

        /// <summary> See ITimelineDrawer.ReleaseAll. </summary>
        public void ReleaseAll()
        {
            foreach (var kv in _active)
                _pool.Release(kv.Value);
            _active.Clear();
            _pool.DetachAllFree();
        }

        private VisualElement CreateLine()
        {
            var line = new VisualElement
            {
                pickingMode = PickingMode.Ignore,
                usageHints = UsageHints.DynamicTransform,
            };
            line.style.position = new StyleEnum<Position>(Position.Absolute);
            line.style.width = _config.lineWidthPx;
            line.style.backgroundColor = _config.lineColor;

            _layer.Add(line); // in its OWN layer, not directly into the container - z-order is fixed by layers
            return line;
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Width of one frame in pixels at Scale = 1. Must match FrameTextDrawer. </summary>
            public float pixelsPerFrame;

            /// <summary> Minimum distance between lines in px. Lines may be FINER than labels: the
            /// line step is derived as a divisor of the label step, so every label still sits on one. </summary>
            public float minLineSpacingPx;

            /// <summary> Minimum distance between LABELS in px; it decides the step lines are divided out
            /// of, so it MUST match FrameTextDrawer's. 0 (an older asset) falls back to <see
            /// cref="DefaultLabelSpacingPx"/>. </summary>
            public float minLabelSpacingPx;

            // The fallback is the LABEL default, not minLineSpacingPx: deriving it from line spacing gives
            // lines their own major step, and under a time format two majors need not divide each other (a
            // label on frame 5 with no line under it). Duplicates FrameTextDrawer's default.

            /// <summary> What FrameTextDrawer.Config's own minLabelSpacingPx defaults to. </summary>
            public const float DefaultLabelSpacingPx = 60f;

            /// <summary> The label spacing this drawer derives its step from, with the fallback applied. </summary>
            public float LabelSpacingPx => minLabelSpacingPx > 0f ? minLabelSpacingPx : DefaultLabelSpacingPx;

            /// <summary> Overscan beyond viewport bounds in px. </summary>
            public float overscanPx;

            /// <summary> Line thickness in px (not scaled by zoom). </summary>
            public float lineWidthPx;

            /// <summary> Line color. </summary>
            public Color lineColor;

            /// <summary> Pool warmup count. </summary>
            public int warmupCount;

            public Config(float pixelsPerFrame, float minLineSpacingPx,
                float overscanPx, float lineWidthPx, Color lineColor, int warmupCount,
                float minLabelSpacingPx = 0f)
            {
                this.pixelsPerFrame = pixelsPerFrame;
                this.minLineSpacingPx = minLineSpacingPx;
                this.minLabelSpacingPx = minLabelSpacingPx;
                this.overscanPx = overscanPx;
                this.lineWidthPx = lineWidthPx;
                this.lineColor = lineColor;
                this.warmupCount = warmupCount;
            }

            public static Config Default => new()
            {
                pixelsPerFrame = 20f,
                minLineSpacingPx = 60f,
                minLabelSpacingPx = 60f,
                overscanPx = 200f,
                lineWidthPx = 1f,
                lineColor = new Color(1f, 1f, 1f, 0.18f),
                warmupCount = 32,
            };
        }
    }
}