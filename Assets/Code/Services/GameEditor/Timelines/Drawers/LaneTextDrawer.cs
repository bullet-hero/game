using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using Unity.Mathematics;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    /// <summary>
    /// Lane labels in the vertical panel (containerVertical): one Label per visible lane.
    /// The same virtualization pattern as FrameTextDrawer, but along the Y axis and without adaptive
    /// step - lanes are discrete, each visible lane gets a label. Label height = lane height,
    /// text centered vertically, so the label sits exactly opposite its lane
    /// in the main container at any zoom.
    ///
    /// Texts come via ITimelineLaneSource with a version - when Version changes, labels
    /// of already visible lanes are reread (track renaming, etc.).
    ///
    /// Labels live in their own layer (CreateVerticalLayer), consistent with FrameTextDrawer -
    /// guarantees stable z-order regardless of when the pool lazily grows.
    /// </summary>
    public sealed class LaneTextDrawer : ITimelineDrawer
    {
        private readonly Config _config;
        private readonly ITimelineLaneSource _source;

        private BaseTimelineView _view;
        private VisualElement _layer;

        private TimelineElementPool<Label> _pool;

        // Only ever created when Config.headerTemplate is set (EventsTimelineView) - every other
        // caller has no header lanes (ITimelineLaneSource.IsHeaderLane defaults to false) and never
        // touches this pool.
        private TimelineElementPool<Label> _headerPool;

        // Value tracks which pool a given lane's Label came from, so Release below returns it to
        // the right one - a lane's header-ness is stable for the lifetime of the source (Events'
        // group layout doesn't change at runtime), but pooled Labels are still reused across
        // different lane indices over time as the viewport scrolls.
        private readonly Dictionary<int, (Label label, bool isHeader)> _active = new();
        private readonly HashSet<int> _needed = new();
        private readonly List<int> _releaseBuffer = new();

        // THE FONT FOLLOWS THE LANE, AND THE TEMPLATE'S best-fit DOES NOT. TimelineLaneText.uxml
        // used to carry `-unity-text-auto-size: best-fit 1px 30px`, which answers a label too narrow
        // for its text by SHRINKING the glyphs - down to one pixel, since that is what the floor
        // said. On a phone's gutter that turned every long track name into a grey smear while the
        // Ellipsis this drawer sets could never fire: auto-size means the text always "fits". A size
        // derived from the lane's own height keeps the two in step (a taller lane is a bigger label,
        // which is the whole reason lane height is a setting) and lets the truncation happen.
        private const float FontHeightRatio = 0.6f;
        private const float MinFontSizePx = 8f;

        /// <summary> Style.uss' --size-text-min, the size a label is never drawn above here. </summary>
        private const float MaxFontSizePx = 30f;

        private float _lastLaneHeight = -1f; // height touched only on scale change
        private int _lastSourceVersion = -1; // texts reread only on version change

        public LaneTextDrawer(Config config, ITimelineLaneSource source)
        {
            _config = config;
            _source = source;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateVerticalLayer("timeline-lane-text-layer");
            _pool = new TimelineElementPool<Label>(() => CreateLabel(false), _config.warmupCount);
            if (_config.headerTemplate != null)
                _headerPool = new TimelineElementPool<Label>(() => CreateLabel(true), _config.headerWarmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var laneHeight = _config.laneHeight;
            if (laneHeight < 1e-3f) return;

            // === (fix) === Раньше firstLane принудительно клэмпился к 0 (`max(firstLane, 0)`),
            // а maxLane считался как "0-based количество" (ContentSize.y/laneHeight - 1). Это
            // работало только пока лейны шли от 0 вверх (тестовые данные). Теперь лейн - это
            // реальный Layer объекта и может быть отрицательным (см. ValueRules.MinLayer/MaxLayer),
            // поэтому весь диапазон считается относительно view.MinLane/MaxLane, а не нуля.
            var firstLane = (int)math.floor((context.ViewportPosition.y - _config.overscanPx) / laneHeight) +
                            _view.MinLane;
            var lastLane = (int)math.ceil((context.ViewportMax.y + _config.overscanPx) / laneHeight) + _view.MinLane;

            firstLane = math.max(firstLane, _view.MinLane);
            lastLane = math.min(lastLane,
                _view.MaxLane - 1); // MaxLane эксклюзивен, последний реальный лейн - MaxLane - 1

            var scaleChanged = !Mathf.Approximately(laneHeight, _lastLaneHeight);
            var sourceChanged = _source.Version != _lastSourceVersion;
            _lastLaneHeight = laneHeight;
            _lastSourceVersion = _source.Version;

            _needed.Clear();
            for (var lane = firstLane; lane <= lastLane; lane++)
                _needed.Add(lane);

            // 1) return to pool - lanes that left the viewport
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var lane in _releaseBuffer)
            {
                var (label, isHeader) = _active[lane];
                PoolFor(isHeader).Release(label);
                _active.Remove(lane);
            }

            // 2) rent missing + positioning
            foreach (var lane in _needed)
            {
                var isHeaderLane = _source.IsHeaderLane(lane);
                var isNew = !_active.TryGetValue(lane, out var entry);
                // A lane's header-ness never changes at runtime (see _active's own doc comment),
                // so isNew is the only case that needs a (re)rent here.
                if (isNew)
                {
                    entry = (PoolFor(isHeaderLane).Rent(), isHeaderLane);
                    _active.Add(lane, entry);
                }

                var label = entry.label;

                label.style.translate = new Translate(0f, (lane - _view.MinLane) * laneHeight);

                // Label height = lane height (for vertical centering) - only on zoom/rent
                if (isNew || scaleChanged)
                {
                    label.style.height = laneHeight;
                    label.style.fontSize = FontSizeFor(laneHeight);
                }

                if (isNew || sourceChanged)
                {
                    var text = _source.GetLaneText(lane);
                    if (label.text != text)
                        label.text = text;
                }
            }
        }

        private TimelineElementPool<Label> PoolFor(bool isHeader) =>
            isHeader && _headerPool != null ? _headerPool : _pool;

        /// <summary> The size a label is drawn at in a lane this tall. </summary>
        private static float FontSizeFor(float laneHeight) =>
            math.clamp(laneHeight * FontHeightRatio, MinFontSizePx, MaxFontSizePx);

        public void Dispose()
        {
            _active.Clear();
        }

        /// <summary> See ITimelineDrawer.ReleaseAll. A label goes back to the pool it came from -
        /// which is what the stored isHeader flag is for, the two pools holding different
        /// templates. </summary>
        public void ReleaseAll()
        {
            foreach (var kv in _active)
                PoolFor(kv.Value.isHeader).Release(kv.Value.label);
            _active.Clear();

            _pool.DetachAllFree();
            _headerPool?.DetachAllFree();
        }

        private Label CreateLabel(bool isHeader)
        {
            var template = isHeader ? _config.headerTemplate : _config.template;

            Label label = null;
            if (template != null)
                label = template.Instantiate().Q<Label>();
            label ??= new Label();

            var centered = _source.CenterLaneText;

            label.pickingMode = PickingMode.Ignore; // don't intercept PointerDown/Move on ScrollView
            label.usageHints = UsageHints.DynamicTransform;
            label.style.position = new StyleEnum<Position>(Position.Absolute);

            // PINNED TO BOTH EDGES OF THE GUTTER, which is what gives the label a width to truncate
            // AGAINST. An absolutely positioned element with neither edge set is sized by its own
            // content, so `text-overflow: ellipsis` had nothing to fire on and a long track name
            // simply drew past the panel. The layer itself spans the vertical container
            // (BaseTimelineView.CreateLayer), so zero on both sides is exactly the gutter's width.
            label.style.left = 0f;
            label.style.right = 0f;
            label.style.unityTextAlign = centered ? TextAnchor.MiddleCenter : TextAnchor.MiddleLeft;
            label.style.overflow = Overflow.Hidden;
            label.style.textOverflow = TextOverflow.Ellipsis;
            label.style.whiteSpace = WhiteSpace.NoWrap;

            // A centred number owns the whole gutter; a name keeps the left gutter it always had.
            label.style.paddingLeft = centered ? 0f : 4f;
            label.style.paddingRight = centered ? 0f : 4f;

            // Into our OWN layer - EXACTLY ONCE, thereafter only style.translate.
            _layer.Add(label);
            return label;
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Optional UXML template; expects a Label inside. null = plain new Label(). </summary>
            public VisualTreeAsset template;

            /// <summary> Optional UXML template for lanes where ITimelineLaneSource.IsHeaderLane is
            /// true (see EventsTimelineView's group-header lanes) - a visually distinct Label
            /// (different size/color) pooled separately from the regular per-track template. null
            /// (the default for every constructor below except the one that takes it explicitly) =
            /// header lanes fall back to the regular template, same as every other timeline that
            /// has no header lanes at all. </summary>
            public VisualTreeAsset headerTemplate;

            /// <summary> Height of one lane in pixels at Scale = 1. Must match TimelineItemsDrawer. </summary>
            public float laneHeight;

            /// <summary> Overscan beyond viewport bounds in px. </summary>
            public float overscanPx;

            /// <summary> Pool warmup count (regular, per-track lanes). </summary>
            public int warmupCount;

            /// <summary> Pool warmup count for headerTemplate - kept separate and small since a
            /// level typically has few group-header lanes on screen at once. Unused while
            /// headerTemplate is null. </summary>
            public int headerWarmupCount;

            public Config(VisualTreeAsset template)
            {
                this.template = template;
                headerTemplate = null;
                laneHeight = 24f;
                overscanPx = 200f;
                warmupCount = 32;
                headerWarmupCount = 4;
            }

            public Config(VisualTreeAsset template,
                float laneHeight, float overscanPx, int warmupCount)
            {
                this.template = template;
                headerTemplate = null;
                this.laneHeight = laneHeight;
                this.overscanPx = overscanPx;
                this.warmupCount = warmupCount;
                headerWarmupCount = 4;
            }

            /// <summary> Overload for timelines with group-header lanes (see EventsTimelineView) -
            /// the only one that sets headerTemplate to something other than null. </summary>
            public Config(VisualTreeAsset template, VisualTreeAsset headerTemplate,
                float laneHeight, float overscanPx, int warmupCount, int headerWarmupCount = 4)
            {
                this.template = template;
                this.headerTemplate = headerTemplate;
                this.laneHeight = laneHeight;
                this.overscanPx = overscanPx;
                this.warmupCount = warmupCount;
                this.headerWarmupCount = headerWarmupCount;
            }

            public static Config Default => new()
            {
                template = null,
                headerTemplate = null,
                laneHeight = 24f,
                overscanPx = 200f,
                warmupCount = 32,
                headerWarmupCount = 4,
            };
        }
    }
}