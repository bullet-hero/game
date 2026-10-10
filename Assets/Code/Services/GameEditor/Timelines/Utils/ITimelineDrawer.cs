using System;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Drawer for one timeline layer, owning a pool of VisualElements added ONCE and reused via
    /// display (virtualization). Draw must be idempotent: bring the layer in line with the context, assuming
    /// nothing about past state. </summary>
    public interface ITimelineDrawer : IDisposable
    {
        /// <summary>
        /// Called once upon registration via BaseTimelineView.RegisterDrawer.
        /// Here the element pool is created and (optionally) warmed up.
        /// </summary>
        void Initialize(BaseTimelineView view);

        /// <summary>
        /// Called on any invalidation (scroll, zoom, resize, data change),
        /// but at most once per frame (coalescing in BaseTimelineView.MarkDirty).
        /// </summary>
        void Draw(in TimelineDrawContext context);

        /// <summary> Gives up every element and lets the pools shed what they keep. Called when the timeline
        /// stops being visible: a hidden subtree is skipped by layout and drawing but not by UI Toolkit's
        /// panel walk. The next Draw rebuilds from nothing. Default: nothing to give up. </summary>
        void ReleaseAll()
        {
        }
    }

    /// <summary> Viewport state at redraw time, in CONTENT PIXELS (scale applied); drawers convert to frames
    /// and lanes via their config. </summary>
    public readonly struct TimelineDrawContext
    {
        /// <summary> Viewport offset = current scroller values (px). </summary>
        public readonly float2 ViewportPosition;

        /// <summary> Visible viewport size (px). </summary>
        public readonly float2 ViewportSize;

        /// <summary> Full content size in px - the frame axis scaled, the lane axis not. </summary>
        public readonly float2 ContentSize;

        /// <summary> Current timeline zoom. HORIZONTAL only: a drawer multiplies pixelsPerFrame by
        /// it and never laneHeight (see BaseTimelineView.ContentSize for why). </summary>
        public readonly float Scale;

        // The content is always wider than the timeline (both pads live in ContentSize), so dividing it by
        // the frame width counts frames of ROOM and put a label on a frame the level lacks. The last frame
        // is carried instead.

        /// <summary> The timeline's own last frame - never a padded one. </summary>
        public readonly int LastFrame;

        /// <summary> Right/bottom viewport boundary (px). </summary>
        public float2 ViewportMax => ViewportPosition + ViewportSize;

        public TimelineDrawContext(float2 viewportPosition, float2 viewportSize, float2 contentSize,
            float scale, int lastFrame)
        {
            ViewportPosition = viewportPosition;
            ViewportSize = viewportSize;
            ContentSize = contentSize;
            Scale = scale;
            LastFrame = lastFrame;
        }
    }
}