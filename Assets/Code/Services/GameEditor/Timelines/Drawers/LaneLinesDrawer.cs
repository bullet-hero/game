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
    /// Horizontal grid lines in the main container, one per lane - the lane-axis counterpart to
    /// FrameLinesDrawer. Register right after FrameLinesDrawer (before TimelineItemsDrawer) so
    /// lines stay BEHIND items regardless of pool lazy-growth order (same z-order reasoning as
    /// FrameLinesDrawer's own doc comment).
    ///
    /// Two placement modes share one class since positioning is the only thing that differs:
    ///   Centered - one line through the middle of each real lane [MinLane, MaxLane).
    ///     Used by LocalTimelineView (Config.Default) to mark each field track's center row.
    ///   Boundaries - one line at every lane edge, INCLUDING the two outer edges (top of
    ///     MinLane, bottom of MaxLane - 1) - MaxLane - MinLane + 1 lines total.
    ///     Used by LevelTimelineView (Config.DefaultBoundaries) to separate Layer rows.
    /// </summary>
    public sealed class LaneLinesDrawer : ITimelineDrawer
    {
        public enum LineMode
        {
            Centered,
            Boundaries
        }

        // ONE EDGE IN THE WHOLE TIMELINE MEANS SOMETHING, and it is the one the avatar sits on:
        // everything on lane 0 draws behind the player, everything from lane 1 up draws in front
        // of it. That is a fact about the LEVEL rather than about this view, so it is drawn rather
        // than left to be remembered - as the avatar's own blue, which is the only colour in the
        // editor that already means "the player".
        //
        // The colour is derived here instead of becoming a field on EditorSettings, for the reason
        // that asset's own header gives: a new field on it deserializes as default out of every
        // existing copy, i.e. a transparent black line nobody can see and nobody can explain. It
        // mirrors AvatarSkinState's colorBackground (AvatarSettings.asset is the authoritative
        // copy of that struct - this is a mirror, and only the hue is load-bearing).
        private static readonly Color AccentColor = new(0.5137255f, 0.7607844f, 0.9568628f, 0.65f);
        private const float AccentWidthPx = 2f;

        /// <summary> The lane whose TOP edge no timeline accents - what the accent parameter is
        /// left at when a surface wants none. </summary>
        public const int NoAccentLane = int.MinValue;

        private readonly Config _config;
        private readonly ITimelineLaneSource _laneSource;
        private readonly int _accentLane;
        private readonly bool _accentOnly;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<VisualElement> _pool;

        private readonly Dictionary<int, VisualElement> _active = new(); // lane (Boundaries: lane edge) -> living line
        private readonly HashSet<int> _needed = new();
        private readonly List<int> _releaseBuffer = new();

        private float _lastContentWidth = -1f; // we touch width only when it actually changes (invalidates layout)

        /// <summary> laneSource: optional - when given, ITimelineLaneSource.IsHeaderLane(lane)
        /// suppresses the line for that lane entirely (see EventsTimelineView's group-header
        /// lanes). Global/Local/AudioTimelineView pass null - every lane gets a line, same as
        /// before this parameter existed. </summary>
        /// <summary> accentLane: the lane whose top edge is drawn in the avatar's colour - the
        /// boundary between what draws behind the player and what draws in front of it. Boundaries
        /// mode only, since a centered line marks a lane rather than an edge between two.
        /// accentOnly: draw NOTHING but that one line, into the lane strip beside the timeline
        /// rather than into the content - the same edge, stated on the axis that names the lanes.
        /// One class owns both so the two can never land on different pixels. </summary>
        public LaneLinesDrawer(Config config, ITimelineLaneSource laneSource = null,
            int accentLane = NoAccentLane, bool accentOnly = false)
        {
            _config = config;
            _laneSource = laneSource;
            _accentLane = accentLane;
            _accentOnly = accentOnly;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = _accentOnly
                ? view.CreateVerticalLayer("timeline-lane-accent-layer")
                : view.CreateContentLayer("timeline-lane-lines-layer");
            _pool = new TimelineElementPool<VisualElement>(CreateLine, _accentOnly ? 1 : _config.warmupCount);
        }

        private bool IsAccent(int lane) => _config.mode == LineMode.Boundaries && lane == _accentLane;

        public void Draw(in TimelineDrawContext context)
        {
            var laneHeight = _config.laneHeight;
            if (laneHeight < 1e-3f) return;

            // Boundaries mode adds one extra edge past the last real lane (MaxLane itself is a
            // valid edge - the bottom of the content); Centered mode stops at the last real lane.
            var lastLane = _config.mode == LineMode.Boundaries ? _view.MaxLane : _view.MaxLane - 1;

            var firstVisible = (int)math.floor((context.ViewportPosition.y - _config.overscanPx) / laneHeight) +
                               _view.MinLane;
            var lastVisible = (int)math.ceil((context.ViewportMax.y + _config.overscanPx) / laneHeight) + _view.MinLane;

            firstVisible = math.max(firstVisible, _view.MinLane);
            lastVisible = math.min(lastVisible, lastLane);

            var contentWidth = context.ContentSize.x;
            var widthChanged = !Mathf.Approximately(contentWidth, _lastContentWidth);

            _needed.Clear();
            for (var lane = firstVisible; lane <= lastVisible; lane++)
            {
                if (_laneSource != null && _laneSource.IsHeaderLane(lane))
                    continue; // no line through a header/spacer lane
                if (_accentOnly && !IsAccent(lane)) continue;
                _needed.Add(lane);
            }

            // 1) return to pool everything that left the viewport or fell outside the new range
            _releaseBuffer.Clear();
            foreach (var kv in _active)
                if (!_needed.Contains(kv.Key))
                    _releaseBuffer.Add(kv.Key);
            foreach (var lane in _releaseBuffer)
            {
                _pool.Release(_active[lane]);
                _active.Remove(lane);
            }

            // 2) rent missing + positioning
            // Centered: shift down by half a lane (minus half the line's own thickness, so the
            // line's visual center - not its top edge - lands exactly on the lane's midpoint).
            // Boundaries: no shift - lane N's edge sits exactly at the top of lane N.
            var centerOffset = _config.mode == LineMode.Centered
                ? laneHeight * 0.5f - _config.lineWidthPx * 0.5f
                : 0f;
            foreach (var lane in _needed)
            {
                var isNew = !_active.TryGetValue(lane, out var line);
                if (isNew)
                {
                    line = _pool.Rent();
                    _active.Add(lane, line);
                }

                line.style.translate = new Translate(0f, (lane - _view.MinLane) * laneHeight + centerOffset);

                // A POOLED LINE CARRIES THE LAST LANE'S LOOK, so the accent is written on every
                // rental rather than once at creation - one element is the accent on one Draw and
                // an ordinary line on the next.
                if (isNew)
                {
                    var accent = IsAccent(lane);
                    line.style.height = accent ? AccentWidthPx : _config.lineWidthPx;
                    line.style.backgroundColor = accent ? AccentColor : _config.lineColor;
                }

                // width = full content width; changes only on zoom/resize - we touch it then. The
                // lane strip has no content width of its own and is sized by its container instead.
                if (_accentOnly) continue;
                if (isNew || widthChanged)
                    line.style.width = contentWidth;
            }

            _lastContentWidth = contentWidth;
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
            line.style.height = _config.lineWidthPx;
            line.style.backgroundColor = _config.lineColor;
            if (_accentOnly) line.style.width = new StyleLength(Length.Percent(100f));

            _layer.Add(line); // in its OWN layer, not directly into the container - z-order is fixed by layers
            return line;
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Height of one lane in pixels at Scale = 1. Must match the timeline's TimelineItemsDrawer/LaneTextDrawer. </summary>
            public float laneHeight;

            /// <summary> Overscan beyond viewport bounds in px. </summary>
            public float overscanPx;

            /// <summary> Line thickness in px (not scaled by zoom). </summary>
            public float lineWidthPx;

            /// <summary> Line color. </summary>
            public Color lineColor;

            /// <summary> Pool warmup count. </summary>
            public int warmupCount;

            /// <summary> Centered = one line through the middle of each real lane; Boundaries = one line at every lane edge, including the two outer edges. </summary>
            public LineMode mode;

            public Config(float laneHeight, float overscanPx,
                float lineWidthPx, Color lineColor, int warmupCount, LineMode mode)
            {
                this.laneHeight = laneHeight;
                this.overscanPx = overscanPx;
                this.lineWidthPx = lineWidthPx;
                this.lineColor = lineColor;
                this.warmupCount = warmupCount;
                this.mode = mode;
            }

            /// <summary> Convenience overload for per-timeline overrides (laneHeight differs between Local/Global) - line thickness/color stay at Default's values. </summary>
            public Config(float laneHeight, float overscanPx, int warmupCount, LineMode mode)
                : this(laneHeight, overscanPx, 1f, new Color(1f, 1f, 1f, 0.12f), warmupCount, mode)
            {
            }

            public static Config Default => new()
            {
                laneHeight = 24f,
                overscanPx = 200f,
                lineWidthPx = 1f,
                lineColor = new Color(1f, 1f, 1f, 0.12f),
                warmupCount = 32,
                mode = LineMode.Centered,
            };

            public static Config DefaultBoundaries => new()
            {
                laneHeight = 24f,
                overscanPx = 200f,
                lineWidthPx = 1f,
                lineColor = new Color(1f, 1f, 1f, 0.12f),
                warmupCount = 32,
                mode = LineMode.Boundaries,
            };
        }
    }
}