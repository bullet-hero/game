using System;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Drawer for a single timeline layer. Owns its own pool of VisualElements,
    /// which are added ONCE to BaseTimelineView containers (on pool creation)
    /// and then reused via display:none/flex - this is the foundation of virtualization.
    ///
    /// Draw contract: the method must be idempotent - bring the visual state of the layer
    /// in line with the provided context, regardless of what was drawn previously.
    /// No incremental assumptions about past state.
    /// </summary>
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

        /// <summary>
        /// Give up every element this drawer holds and let its pools shed what they keep in the
        /// panel. Called when the timeline stops being visible: a hidden subtree is skipped by
        /// layout and by drawing but NOT by UI Toolkit's own per-frame panel walk, so a tab
        /// switched away from went on costing exactly what it cost while it was open (see
        /// Docs/Plans/UI_PANEL_COST_PLAN.md for the measurement). The next Draw rebuilds from
        /// nothing, which the idempotence contract above already requires.
        ///
        /// Default: nothing to give up. A drawer owning a pool overrides it.
        /// </summary>
        void ReleaseAll()
        {
        }
    }

    /// <summary>
    /// Snapshot of the viewport state at redraw time. All values are in CONTENT PIXELS
    /// (already accounting for scale). Conversion to domain units (frames, lanes)
    /// is the responsibility of the specific drawer via its config.
    /// </summary>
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

        // THE CONTENT IS WIDER THAN THE TIMELINE, always, and deriving one from the other is what
        // put a label on a frame the level does not have. Both pads live inside ContentSize, so
        // dividing it by the frame width answers "how many frames of ROOM are there" - a question
        // no ruler is asking. The last frame is carried instead.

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