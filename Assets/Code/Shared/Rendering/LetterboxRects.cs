using UnityEngine;

namespace BH.Shared.Rendering
{
    // The rectangle difference `target - frame`, and it exists because NOTHING clears the part of the
    // backbuffer a letterboxed camera never draws into. URP imports the backbuffer with
    // `clearOnFirstUse` off for every camera that is not compositing offscreen UI for an HDR display,
    // and a camera's own clear honours its viewport - so the bars are whatever the swap-chain image
    // held before. On a desktop that reads as stable black and looks intentional; on a tile-based
    // mobile GPU the tiles outside the viewport are never resolved and the bars flicker with old
    // frames, which is exactly what was reported. Painting them is the fix, and it is the same one
    // URP applies to itself (`OffscreenUICoverPrepass`, a full-screen-viewport black blit).
    //
    // Four rects rather than the two `CameraMath.CalculateCameraTargetRect` can actually produce: the
    // decomposition costs nothing extra and stays correct if a camera rect is ever off-centre, which
    // a two-rect version would silently get wrong.

    /// <summary> Splits the area of <c>target</c> not covered by <c>frame</c> into axis-aligned rects,
    /// in render-target pixels (origin bottom-left, as <c>CommandBuffer.SetViewport</c> takes them). </summary>
    public static class LetterboxRects
    {
        /// <summary> A bar thinner than this is not worth a draw call and is likely a rounding artefact. </summary>
        public const float MinBarSize = 0.5f;

        /// <summary> Maximum number of bars <see cref="Calculate"/> can write. </summary>
        public const int MaxCount = 4;

        /// <summary> Writes the bars into <paramref name="bars"/> (at least <see cref="MaxCount"/> long)
        /// and returns how many were written. Zero means the frame covers the target. </summary>
        public static int Calculate(Rect target, Rect frame, Rect[] bars)
        {
            if (bars == null || bars.Length < MaxCount) return 0;

            // A degenerate or absent frame means "the camera draws nowhere we can prove" - filling the
            // whole target black would then paint over a perfectly good full-screen frame, so bail out.
            if (frame.width <= MinBarSize || frame.height <= MinBarSize) return 0;

            var left = Mathf.Max(target.xMin, frame.xMin);
            var right = Mathf.Min(target.xMax, frame.xMax);
            var bottom = Mathf.Max(target.yMin, frame.yMin);
            var top = Mathf.Min(target.yMax, frame.yMax);

            if (right - left <= MinBarSize || top - bottom <= MinBarSize) return 0;

            var count = 0;

            // Left and right span the target's full height; bottom and top only the frame's own width,
            // so the four never overlap and no pixel is painted twice.
            Add(ref count, bars, target.xMin, target.yMin, left - target.xMin, target.height);
            Add(ref count, bars, right, target.yMin, target.xMax - right, target.height);
            Add(ref count, bars, left, target.yMin, right - left, bottom - target.yMin);
            Add(ref count, bars, left, top, right - left, target.yMax - top);

            return count;
        }

        private static void Add(ref int count, Rect[] bars, float x, float y, float width, float height)
        {
            if (width <= MinBarSize || height <= MinBarSize) return;
            bars[count++] = new Rect(x, y, width, height);
        }
    }
}
