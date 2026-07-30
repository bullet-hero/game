using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using UnityEngine.UIElements;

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

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<Label> _pool;

        private readonly Dictionary<int, Label> _active = new();     // frame -> living Label
        private readonly HashSet<int> _needed = new();               // frames needed in the current Draw
        private readonly List<int> _releaseBuffer = new();           // cannot mutate _active inside a foreach over it
        private readonly Dictionary<int, string> _textCache = new(); // int.ToString() cache — zero allocations when scrolling back and forth

        public FrameTextDrawer(Config config)
        {
            _config = config;
        }
        public FrameTextDrawer(VisualTreeAsset template)
        {
            _config = new Config(template);
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateHorizontalLayer("timeline-frame-text-layer");
            _pool = new TimelineElementPool<Label>(CreateLabel, _config.warmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var startPad = _view.StartPadFrames;
            if (!TimelineRulerMath.TryGetVisibleRange(in context, _config.pixelsPerFrame,
                    _config.minLabelSpacingPx, _config.overscanPx, startPad,
                    out var first, out var last, out var step, out var frameWidth))
                return;

            _needed.Clear();
            for (var frame = first; frame <= last; frame += step)
                _needed.Add(frame);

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
                    label.text = GetFrameText(frame);
                    _active.Add(frame, label);
                }

                // translate, not left: doesn't invalidate layout, only transform changes
                label.style.translate = new Translate((frame + startPad) * frameWidth, 0f);
            }
        }

        public void Dispose()
        {
            // elements themselves live in the view hierarchy and will die with it
            _active.Clear();
            _textCache.Clear();
        }

        private string GetFrameText(int frame)
        {
            if (!_textCache.TryGetValue(frame, out var text))
            {
                text = frame.ToString();
                _textCache.Add(frame, text);
            }
            return text;
        }

        private Label CreateLabel()
        {
            Label label = null;
            if (_config.template != null)
                label = _config.template.Instantiate().Q<Label>();
            label ??= new Label();

            label.pickingMode = PickingMode.Ignore;         // don't intercept PointerDown/Move on ScrollView (otherwise drag will break)
            label.usageHints = UsageHints.DynamicTransform; // hint to renderer: element is frequently moved via transform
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
            /// <summary> Overscan beyond viewport bounds, so labels don't appear exactly at the screen edge. </summary>
            public float overscanPx;
            /// <summary> Number of Labels to pre-create in the pool during initialization. </summary>
            public int warmupCount;

            public Config(VisualTreeAsset template)
            {
                this.template = template;
                pixelsPerFrame = 20f;
                minLabelSpacingPx = 60f;
                overscanPx = 200f;
                warmupCount = 32;
            }
            public Config(VisualTreeAsset template, float pixelsPerFrame,
                float minLabelSpacingPx, float overscanPx, int warmupCount)
            {
                this.template = template;
                this.pixelsPerFrame = pixelsPerFrame;
                this.minLabelSpacingPx = minLabelSpacingPx;
                this.overscanPx = overscanPx;
                this.warmupCount = warmupCount;
            }
        
            public static Config Default => new()
            {
                template = null,
                pixelsPerFrame = 20f,
                minLabelSpacingPx = 60f,
                overscanPx = 200f,
                warmupCount = 32,
            };
        }
    }
}