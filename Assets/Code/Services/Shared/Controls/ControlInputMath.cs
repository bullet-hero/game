using BH.Core.Utils;
using BH.Shared.Rendering;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Controls
{
    // The one place screen pixels become normalized camera coordinates, and the reason drivers deal in
    // pixels for exactly one line each. Two conventions meet here and neither is negotiable: the Input
    // System reports a pointer in SCREEN pixels with y up from the bottom, while the level occupies
    // only part of that screen when its authored aspect differs from the device's. A driver that skips
    // either step is off by the bars, or upside down, or both.
    //
    // THE VIEWPORT IS NOT `camera.rect` ANY MORE, and reading it there would be wrong rather than
    // merely stale: the camera is deliberately full-screen at a constant pixel size, because a
    // viewport that moved every frame made URP reallocate its render targets and cost 30 to 45 ms a
    // frame on Android (`Docs/Issues/CAMERA_LETTERBOX_HISTORY.md`). The letterbox is applied when the
    // frame is composited, and `LetterboxState` is where both that composite and this read it.

    /// <summary>
    /// Screen-pixel to normalized-camera conversions shared by every pointer-shaped driver.
    /// </summary>
    public static class ControlInputMath
    {
        /// <summary> A pointer position in screen pixels to a normalized position inside the camera's
        /// viewport: (0, 0) at its centre, (±1, ±1) at its corners, y up. </summary>
        public static float2 ScreenToNormalized(float2 screenPixels)
        {
            var screen = CameraMath.GetScreenRealSize();

            return ScreenToNormalized(screenPixels, screen, LetterboxState.Viewport);
        }

        /// <summary> The pure form: no Camera, so the viewport math itself is testable. </summary>
        public static float2 ScreenToNormalized(float2 screenPixels, float2 screenSize, Rect viewport)
        {
            var width = math.abs(viewport.width) > math.EPSILON ? viewport.width : 1f;
            var height = math.abs(viewport.height) > math.EPSILON ? viewport.height : 1f;

            var fraction = new float2(
                math.abs(screenSize.x) > math.EPSILON ? screenPixels.x / screenSize.x : 0.5f,
                math.abs(screenSize.y) > math.EPSILON ? screenPixels.y / screenSize.y : 0.5f);

            var inViewport = new float2(
                (fraction.x - viewport.x) / width,
                (fraction.y - viewport.y) / height);

            // [0, 1] inside the viewport becomes [-1, 1] around its centre.
            return inViewport * 2f - 1f;
        }

        /// <summary> A pointer movement in screen pixels to a movement in normalized camera units - the
        /// same span a position uses, so sensitivity means the same thing in both modes. </summary>
        public static float2 PixelDeltaToNormalized(float2 deltaPixels)
        {
            var screen = CameraMath.GetScreenRealSize();

            return PixelDeltaToNormalized(deltaPixels, screen, LetterboxState.Viewport);
        }

        public static float2 PixelDeltaToNormalized(float2 deltaPixels, float2 screenSize, Rect viewport)
        {
            var pixels = new float2(
                screenSize.x * (math.abs(viewport.width) > math.EPSILON ? viewport.width : 1f),
                screenSize.y * (math.abs(viewport.height) > math.EPSILON ? viewport.height : 1f));

            return new float2(
                math.abs(pixels.x) > math.EPSILON ? deltaPixels.x * 2f / pixels.x : 0f,
                math.abs(pixels.y) > math.EPSILON ? deltaPixels.y * 2f / pixels.y : 0f);
        }

        /// <summary> A screen-pixel position as a fraction of the whole screen, y up. On-screen control
        /// layout is expressed in this space, since a thumb reaches for a place on the SCREEN rather
        /// than a place inside the letterboxed image. </summary>
        public static float2 ScreenToFraction(float2 screenPixels)
        {
            var screen = CameraMath.GetScreenRealSize();
            return new float2(
                math.abs(screen.x) > math.EPSILON ? screenPixels.x / screen.x : 0f,
                math.abs(screen.y) > math.EPSILON ? screenPixels.y / screen.y : 0f);
        }

        /// <summary> Applies a response curve to a stick deflection, keeping direction and the [0, 1]
        /// magnitude range: 1 is linear, higher favours small movements. </summary>
        public static float2 ApplyResponseCurve(float2 value, float curve)
        {
            if (curve <= 0f || math.abs(curve - 1f) < math.EPSILON) return value;

            var length = math.length(value);
            if (length <= math.EPSILON) return float2.zero;

            var shaped = math.pow(math.saturate(length), curve);
            return value / length * shaped;
        }
    }
}
