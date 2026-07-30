using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary>
    /// Vertical grid lines in the main container, aligned with frame labels.
    /// Register FIRST (before TimelineItemsDrawer) — the layer is created in Initialize,
    /// and layer creation order defines z-order, so lines are always BEHIND items,
    /// even when the pool lazily adds elements during scroll.
    ///
    /// Step and range are calculated using the same TimelineRulerMath as FrameTextDrawer —
    /// alignment of lines with labels is guaranteed by construction, not by tuning constants.
    /// </summary>
    public sealed class FrameLinesDrawer : ITimelineDrawer
    {
        private readonly Config _config;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<VisualElement> _pool;

        private readonly Dictionary<int, VisualElement> _active = new(); // frame -> living line
        private readonly HashSet<int> _needed = new();
        private readonly List<int> _releaseBuffer = new();

        private float _lastContentHeight = -1f; // we touch height only when it actually changes (invalidates layout)

        public FrameLinesDrawer(Config config)
        {
            _config = config;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateContentLayer("timeline-frame-lines-layer");
            _pool = new TimelineElementPool<VisualElement>(CreateLine, _config.warmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var startPad = _view.StartPadFrames;
            if (!TimelineRulerMath.TryGetVisibleRange(in context, _config.pixelsPerFrame,
                    _config.minLineSpacingPx, _config.overscanPx, startPad,
                    out var first, out var last, out var step, out var frameWidth))
                return;

            var contentHeight = context.ContentSize.y;
            var heightChanged = !Mathf.Approximately(contentHeight, _lastContentHeight);

            _needed.Clear();
            for (var frame = first; frame <= last; frame += step)
                _needed.Add(frame);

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

                // height = full content height; changes only on zoom/resize — we touch it then
                if (isNew || heightChanged)
                    line.style.height = contentHeight;
            }

            _lastContentHeight = contentHeight;
        }

        public void Dispose()
        {
            _active.Clear();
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

            _layer.Add(line); // in its OWN layer, not directly into the container — z-order is fixed by layers
            return line;
        }
        
        [Serializable]
        public struct Config
        {
            /// <summary> Width of one frame in pixels at Scale = 1. Must match FrameTextDrawer. </summary>
            public float pixelsPerFrame;
            /// <summary>
            /// Minimum distance between lines in px. MUST match MinLabelSpacingPx
            /// in FrameTextDrawer — then the grid step will be the same, and lines will sit exactly under labels.
            /// </summary>
            public float minLineSpacingPx;
            /// <summary> Overscan beyond viewport bounds in px. </summary>
            public float overscanPx;
            /// <summary> Line thickness in px (not scaled by zoom). </summary>
            public float lineWidthPx;
            /// <summary> Line color. </summary>
            public Color lineColor;
            /// <summary> Pool warmup count. </summary>
            public int warmupCount;

            public Config(float pixelsPerFrame, float minLineSpacingPx,
                float overscanPx, float lineWidthPx, Color lineColor, int warmupCount)
            {
                this.pixelsPerFrame = pixelsPerFrame;
                this.minLineSpacingPx = minLineSpacingPx;
                this.overscanPx = overscanPx;
                this.lineWidthPx = lineWidthPx;
                this.lineColor = lineColor;
                this.warmupCount = warmupCount;
            }

            public static Config Default => new()
            {
                pixelsPerFrame = 20f,
                minLineSpacingPx = 60f,
                overscanPx = 200f,
                lineWidthPx = 1f,
                lineColor = new Color(1f, 1f, 1f, 0.18f),
                warmupCount = 32,
            };
        }
    }
}