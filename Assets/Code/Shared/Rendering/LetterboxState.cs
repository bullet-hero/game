using UnityEngine;

namespace BH.Shared.Rendering
{
    // A MUTABLE STATIC with ONE writer, `GameCameraService` (a second means this stops being a static): a
    // renderer feature is built by the pipeline asset, so nothing injects into it. Full screen is the
    // identity; a writer that forgets to reset boxes the NEXT screen, so Dispose resets.

    /// <summary> The normalized viewport the level occupies, in Unity's bottom-up viewport space.
    /// The whole screen when nothing is letterboxing. </summary>
    public static class LetterboxState
    {
        /// <summary> The identity: no bars, the level owns the screen. </summary>
        public static readonly Rect FullScreen = new(0f, 0f, 1f, 1f);

        /// <summary> A rect this close to the full screen is not worth a pass - at any real
        /// resolution it is under half a pixel of bar. </summary>
        private const float Epsilon = 0.0005f;

        public static Rect Viewport { get; set; } = FullScreen;

        /// <summary> Whether the level occupies less than the whole screen, i.e. whether there is
        /// anything for the composite to scale and any bars to paint. </summary>
        public static bool IsLetterboxed =>
            Viewport.width < 1f - Epsilon || Viewport.height < 1f - Epsilon ||
            Viewport.x > Epsilon || Viewport.y > Epsilon;

        public static void Reset() => Viewport = FullScreen;
    }
}
