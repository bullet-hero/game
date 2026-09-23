using UnityEngine;

namespace BH.Shared.Rendering
{
    // THE LETTERBOX USED TO BE `camera.rect`, AND READING IT THERE WAS FREE. It is not there any
    // more: writing a viewport that moves every frame made URP resize its intermediate targets every
    // frame, which cost 30 to 45 ms per frame on Android against 20 ms for the same letterbox
    // standing still - `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` has the measurement and the three
    // hypotheses it refuted. The camera now renders full-screen at a constant size and the letterbox
    // is applied when the frame is composited, so the rect has to live somewhere both the renderer
    // feature and the input path can read it, and they share no assembly but this one.
    //
    // A MUTABLE STATIC, like `OverlayUICompositeFeature.Current` and `.Suppressed` beside it, for the
    // same reason: a renderer feature is instantiated by the pipeline asset, not by the container, so
    // nothing can be injected into it. The writer is `GameCameraService` and there is exactly one -
    // if a second appears, this stops being a static.
    //
    // FULL SCREEN IS THE IDENTITY AND THE DEFAULT, so every screen that has no level behind it - the
    // menu, the editor, a scene mid-load - behaves exactly as it did before this existed, and both
    // composite passes skip themselves. A writer that forgets to reset leaves the NEXT screen boxed,
    // which is why `GameCameraService.Dispose` resets rather than trusting the next writer.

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
