using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // One layer, not two. MarkersDrawer needs a flag in the ruler because a marker is a single point
    // an author has to be able to find; a beat grid is continuous by nature - it reads as texture
    // behind the content, and a flag per beat would be a solid bar of them. That also frees this
    // drawer from the registration-order bind that file's header documents: it only ever owns a
    // content layer, so registering it early (below the clips, above the frame lines) is enough.
    //
    // Downbeats are drawn wider and brighter rather than in a different colour: the colour already
    // means "which tempo section is this", and overloading it would make a segment's own colour
    // unreadable on exactly the lines the author counts by.

    /// <summary>
    /// Draws the level's beat grid behind a timeline's content: one thin line per beat (or per
    /// subdivision), heavier on the first beat of each bar, tinted with the owning segment's colour.
    /// Informational only - every element is PickingMode.Ignore.
    ///
    /// Frames arrive from an <see cref="ITimelineBeatSource"/> already in the owning timeline's own
    /// frame space (see <see cref="TimelineBeatMath"/>); this drawer never converts and never reads
    /// the level.
    /// </summary>
    public sealed class BeatGridDrawer : ITimelineDrawer
    {
        private readonly Config _config;
        private readonly ITimelineBeatSource _source;

        private BaseTimelineView _view;
        private VisualElement _layer;
        private TimelineElementPool<VisualElement> _pool;

        private readonly Dictionary<int, VisualElement> _active = new();
        private readonly Dictionary<int, Entry> _visible = new();
        private readonly List<int> _releaseBuffer = new();

        private int _lastBeatVersion = int.MinValue;
        private float _lastContentHeight = -1f;

        public BeatGridDrawer(Config config, ITimelineBeatSource source)
        {
            _config = config;
            _source = source;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _layer = view.CreateContentLayer("timeline-beat-grid-layer");
            _pool = new TimelineElementPool<VisualElement>(CreateLine, _config.warmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return;

            // Same idempotence rule MarkersDrawer states: a version bump can mean a retimed or
            // recoloured line that stayed visible, and neither shows up in the frame->element diff.
            var version = _source.BeatVersion;
            if (version != _lastBeatVersion)
            {
                _lastBeatVersion = version;
                ReleaseAll();
            }

            var contentHeight = context.ContentSize.y;
            var heightChanged = !Mathf.Approximately(contentHeight, _lastContentHeight);
            if (heightChanged) _lastContentHeight = contentHeight;

            var startPad = _view.ContentOffsetFrames;
            var minX = context.ViewportPosition.x - _config.overscanPx;
            var maxX = context.ViewportMax.x + _config.overscanPx;

            // Below this the lines are closer together than they are thick, and the grid stops being
            // a grid - it becomes a wash of colour over the content. Skipping is better than drawing
            // hundreds of elements nobody can tell apart.
            var spacingPx = _source.Beats.Count > 1
                ? (_source.Beats[1].Frame - _source.Beats[0].Frame) * frameWidth
                : float.MaxValue;
            if (spacingPx < _config.minSpacingPx)
            {
                ReleaseAll();
                return;
            }

            _visible.Clear();
            var beats = _source.Beats;
            for (var i = 0; i < beats.Count; i++)
            {
                var beat = beats[i];
                var x = (beat.Frame + startPad) * frameWidth;
                if (x < minX) continue;
                if (x > maxX) break; // frame-ascending, so everything after this is off-screen too
                _visible[beat.Frame] = new Entry(beat.IsDownbeat, beat.Color);
            }

            _releaseBuffer.Clear();
            foreach (var pair in _active)
                if (!_visible.ContainsKey(pair.Key))
                    _releaseBuffer.Add(pair.Key);
            foreach (var frame in _releaseBuffer)
            {
                _pool.Release(_active[frame]);
                _active.Remove(frame);
            }

            foreach (var pair in _visible)
            {
                var frame = pair.Key;
                var entry = pair.Value;

                if (!_active.TryGetValue(frame, out var line))
                {
                    line = _pool.Rent();
                    Paint(line, entry);
                    line.style.height = contentHeight;
                    _active.Add(frame, line);
                }
                else if (heightChanged)
                {
                    line.style.height = contentHeight;
                }

                var width = entry.IsDownbeat ? _config.downbeatWidthPx : _config.lineWidthPx;
                line.style.translate = new Translate((frame + startPad) * frameWidth - width * 0.5f, 0f);
            }
        }

        public void Dispose()
        {
            _active.Clear();
            _visible.Clear();
        }

        /// <summary> See ITimelineDrawer.ReleaseAll - also the drawer's own "the grid changed
        /// wholesale" path, which is why it was here before the interface had the member. </summary>
        public void ReleaseAll()
        {
            foreach (var pair in _active) _pool.Release(pair.Value);
            _active.Clear();
            _pool.DetachAllFree();
        }

        private void Paint(VisualElement line, in Entry entry)
        {
            var color = entry.Color;
            var opacity = entry.IsDownbeat ? _config.downbeatOpacity : _config.lineOpacity;

            line.style.width = entry.IsDownbeat ? _config.downbeatWidthPx : _config.lineWidthPx;
            line.style.backgroundColor = new Color(color.r, color.g, color.b, color.a * opacity);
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

            _layer.Add(line);
            return line;
        }

        private readonly struct Entry
        {
            public readonly bool IsDownbeat;
            public readonly Color Color;

            public Entry(bool isDownbeat, Color color)
            {
                IsDownbeat = isDownbeat;
                Color = color;
            }
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Width of one frame in pixels at Scale = 1. Must match the other drawers. </summary>
            public float pixelsPerFrame;

            /// <summary> Ordinary beat line thickness in px (not scaled by zoom). </summary>
            public float lineWidthPx;

            /// <summary> First-beat-of-a-bar thickness in px. </summary>
            public float downbeatWidthPx;

            /// <summary> Multiplies the segment's own alpha for ordinary beats. </summary>
            public float lineOpacity;

            /// <summary> The same for downbeats - higher, so bars stay countable at a glance. </summary>
            public float downbeatOpacity;

            /// <summary> Below this on-screen spacing the whole grid is skipped, since lines closer
            /// together than they are thick read as a wash rather than as a grid. </summary>
            public float minSpacingPx;

            /// <summary> Overscan beyond viewport bounds, so a line doesn't pop in at the screen edge. </summary>
            public float overscanPx;

            /// <summary> Elements to pre-create during initialization. </summary>
            public int warmupCount;

            public static Config Default => new()
            {
                pixelsPerFrame = 20f,
                lineWidthPx = 1f,
                downbeatWidthPx = 2f,
                lineOpacity = 0.25f,
                downbeatOpacity = 0.5f,
                minSpacingPx = 4f,
                overscanPx = 200f,
                warmupCount = 32,
            };
        }
    }
}