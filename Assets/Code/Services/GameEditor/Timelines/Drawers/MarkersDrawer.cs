using System;
using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using UnityEngine;
using UnityEngine.UIElements;

namespace BH.Services.GameEditor.Timelines.Drawers
{
    // Two constraints pull this drawer's registration position in opposite directions, and the way
    // they are reconciled is the one non-obvious thing here. A drawer creates ALL of its layers in
    // Initialize, and layer creation order is z-order per container - so one registration index has
    // to satisfy both containers at once. The line must sit BELOW the clips/points (it is context,
    // not content), which forces registration before TimelineItemsDrawer; that in turn puts the flag
    // layer below FrameTextDrawer's, where a full-height flag would end up behind the frame numbers.
    // The flag is therefore anchored to the BOTTOM of the ruler instead of filling it - the numbers
    // sit above it and the two never overlap, so their relative z-order stops mattering. This is the
    // same trick, for the same reason, that TimeArrowDrawer.CreateFrameBar documents.
    //
    // Splitting this into two separate drawers (one per container) would buy the freedom to register
    // them at different indices, at the cost of duplicating the whole pool/diff loop - rejected: the
    // bottom-anchored flag makes the freedom unnecessary.

    /// <summary>
    /// Draws the level's markers on top of a timeline: a thin full-height line in the main container
    /// and a small colored flag at the bottom of the frame ruler (containerHorizontal), both taking
    /// their color from the marker's own Marker.Color4. Purely informational - every element is
    /// PickingMode.Ignore, so the ruler still scrubs and clips still take their own clicks.
    ///
    /// Frames come from an ITimelineMarkerSource already expressed in the owning timeline's own
    /// frame space (see TimelineMarkerMath) - this drawer never converts and never reads the level.
    ///
    /// Virtualization follows FrameTextDrawer: only markers inside the viewport (+ overscan) hold a
    /// live element, the rest wait in the pool. The source list is frame-ascending, so the scan
    /// stops at the first marker past the right edge instead of walking all of them.
    /// </summary>
    public sealed class MarkersDrawer : ITimelineDrawer
    {
        private readonly Config _config;
        private readonly ITimelineMarkerSource _source;

        private BaseTimelineView _view;
        private VisualElement _lineLayer;
        private VisualElement _flagLayer;
        private TimelineElementPool<VisualElement> _linePool;
        private TimelineElementPool<VisualElement> _flagPool;

        private readonly Dictionary<int, Entry> _active = new(); // frame -> living pair
        private readonly Dictionary<int, Color> _visible = new(); // frame -> color, rebuilt every Draw
        private readonly List<int> _releaseBuffer = new(); // cannot mutate _active inside a foreach over it

        private int _lastMarkerVersion = int.MinValue;
        private float _lastContentHeight = -1f; // line height is touched only when it really changes

        public MarkersDrawer(Config config, ITimelineMarkerSource source)
        {
            _config = config;
            _source = source;
        }

        public void Initialize(BaseTimelineView view)
        {
            _view = view;
            _lineLayer = view.CreateContentLayer("timeline-marker-line-layer");
            _flagLayer = view.CreateHorizontalLayer("timeline-marker-flag-layer");
            _linePool = new TimelineElementPool<VisualElement>(CreateLine, _config.warmupCount);
            _flagPool = new TimelineElementPool<VisualElement>(CreateFlag, _config.warmupCount);
        }

        public void Draw(in TimelineDrawContext context)
        {
            var frameWidth = _config.pixelsPerFrame * context.Scale;
            if (frameWidth < 1e-3f) return;

            // A version bump can mean a recolor or a reframe of a marker that stayed visible, and
            // neither shows up in the frame->element diff below. Dropping everything is what makes
            // the pass idempotent (see ITimelineDrawer's Draw contract) - the pool keeps the cost
            // to a display flip, and this only runs on a real data change, not on scroll or zoom.
            var version = _source.MarkerVersion;
            if (version != _lastMarkerVersion)
            {
                _lastMarkerVersion = version;
                ReleaseAll();
            }

            var contentHeight = context.ContentSize.y;
            var heightChanged = !Mathf.Approximately(contentHeight, _lastContentHeight);
            if (heightChanged) _lastContentHeight = contentHeight;

            var startPad = _view.ContentOffsetFrames;
            var minX = context.ViewportPosition.x - _config.overscanPx;
            var maxX = context.ViewportMax.x + _config.overscanPx;

            _visible.Clear();
            var markers = _source.Markers;
            for (var i = 0; i < markers.Count; i++)
            {
                var marker = markers[i];
                var x = (marker.Frame + startPad) * frameWidth;
                if (x < minX) continue;
                if (x > maxX) break; // frame-ascending, so everything after this is off-screen too
                _visible[marker.Frame] = marker.Color;
            }

            // 1) return to pool - everything that left the viewport
            _releaseBuffer.Clear();
            foreach (var pair in _active)
                if (!_visible.ContainsKey(pair.Key))
                    _releaseBuffer.Add(pair.Key);
            foreach (var frame in _releaseBuffer)
            {
                Release(_active[frame]);
                _active.Remove(frame);
            }

            // 2) rent missing ones, position all visible
            foreach (var pair in _visible)
            {
                var frame = pair.Key;
                if (!_active.TryGetValue(frame, out var entry))
                {
                    entry = new Entry(_linePool.Rent(), _flagPool.Rent());
                    Paint(entry, pair.Value);
                    entry.Line.style.height = contentHeight;
                    _active.Add(frame, entry);
                }
                else if (heightChanged)
                {
                    entry.Line.style.height = contentHeight;
                }

                // translate, not left: doesn't invalidate layout, only transform changes
                var x = (frame + startPad) * frameWidth;
                entry.Line.style.translate = new Translate(x, 0f);
                entry.Flag.style.translate = new Translate(x - _config.flagWidthPx * 0.5f, 0f);
            }
        }

        public void Dispose()
        {
            // elements themselves live in the view hierarchy and will die with it
            _active.Clear();
            _visible.Clear();
        }

        /// <summary> See ITimelineDrawer.ReleaseAll. Two pools here, one per layer - the line in the
        /// content and the flag in the ruler - and both have to shed. </summary>
        public void ReleaseAll()
        {
            foreach (var pair in _active)
                Release(pair.Value);
            _active.Clear();

            _linePool.DetachAllFree();
            _flagPool.DetachAllFree();
        }

        private void Release(in Entry entry)
        {
            _linePool.Release(entry.Line);
            _flagPool.Release(entry.Flag);
        }

        private void Paint(in Entry entry, Color color)
        {
            // The flag carries the authored color as-is; the line fades it, since a full-height
            // opaque stripe over every clip reads as content rather than as an annotation.
            entry.Flag.style.backgroundColor = color;
            entry.Line.style.backgroundColor = new Color(color.r, color.g, color.b,
                color.a * _config.lineOpacity);
        }

        private VisualElement CreateLine()
        {
            var line = NewElement();
            line.style.width = _config.lineWidthPx;

            // A template clones INSIDE the element - the root itself stays ours, so backgroundColor
            // keeps carrying the marker's color either way (see Paint).
            if (_config.lineTemplate != null) _config.lineTemplate.CloneTree(line);

            _lineLayer.Add(line);
            return line;
        }

        private VisualElement CreateFlag()
        {
            var flag = NewElement();
            flag.style.width = _config.flagWidthPx;
            flag.style.height = _config.flagHeightPx;
            flag.style.bottom = 0f; // see the header comment - keeps the flag clear of the frame numbers

            if (_config.flagTemplate != null) _config.flagTemplate.CloneTree(flag);

            _flagLayer.Add(flag);
            return flag;
        }

        private static VisualElement NewElement()
        {
            var element = new VisualElement
            {
                pickingMode = PickingMode.Ignore, // markers are informational - never intercept a scrub or a clip click
                usageHints = UsageHints.DynamicTransform, // hint to renderer: element is frequently moved via transform
            };
            element.style.position = new StyleEnum<Position>(Position.Absolute);
            return element;
        }

        private readonly struct Entry
        {
            public readonly VisualElement Line;
            public readonly VisualElement Flag;

            public Entry(VisualElement line, VisualElement flag)
            {
                Line = line;
                Flag = flag;
            }
        }

        [Serializable]
        public struct Config
        {
            /// <summary> Optional UXML template cloned inside the line element. null = plain colored bar. </summary>
            public VisualTreeAsset lineTemplate;

            /// <summary> Optional UXML template cloned inside the flag element. null = plain colored box. </summary>
            public VisualTreeAsset flagTemplate;

            /// <summary> Width of one frame in pixels at Scale = 1. Must match the other drawers. </summary>
            public float pixelsPerFrame;

            /// <summary> Line thickness in px (not scaled by zoom). </summary>
            public float lineWidthPx;

            /// <summary> Multiplies the marker's own alpha for the line only, so a full-height stripe
            /// stays readable as an annotation over the clips it crosses. </summary>
            public float lineOpacity;

            /// <summary> Flag width in px (not scaled by zoom); the flag is centered on its frame. </summary>
            public float flagWidthPx;

            /// <summary> Flag height in px, measured up from the bottom of the frame ruler. </summary>
            public float flagHeightPx;

            /// <summary> Overscan beyond viewport bounds, so a marker doesn't pop in at the screen edge. </summary>
            public float overscanPx;

            /// <summary> Elements to pre-create in EACH of the two pools during initialization. </summary>
            public int warmupCount;

            public static Config Default => new()
            {
                lineTemplate = null,
                flagTemplate = null,
                pixelsPerFrame = 20f,
                lineWidthPx = 1f,
                lineOpacity = 0.35f,
                flagWidthPx = 6f,
                flagHeightPx = 6f,
                overscanPx = 200f,
                warmupCount = 16,
            };
        }
    }
}