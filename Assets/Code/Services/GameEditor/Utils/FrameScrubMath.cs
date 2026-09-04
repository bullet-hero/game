using BH.SDK.Rules;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // HOW FAR ONE DRAG MOVES THE PLAYHEAD, and the only thing that decides it is the LEVEL'S
    // FRAMERATE. Never the number being dragged, which is what every other numeric field in this
    // project takes and what this replaced - UIUtils.CalculateIntDragSensitivity, Unity's own,
    // `max(1, sqrt(|value|) * 0.03)` truncated to a whole number by the `long` overload the call
    // resolved to. Past frame 1111 that is 2 and past 4444 it is 3, so about eighteen seconds into a
    // 60fps level the playhead began skipping every other frame - and WHICH frames were unreachable
    // depended on where in the level the author happened to be. A frame is an address here, so a
    // rate that varies with the address is not a coarse tool, it is a broken one.
    //
    // The rate is a TIME rather than a frame count: `PointsPerSecond` panel points of drag move the
    // playhead by one second of level, so the same stroke covers the same amount of MUSIC in a 24fps
    // level and a 60fps one - which is the question an author is actually asking when they scrub.
    // `MaxFramesPerPoint` caps it, so no framerate can make the tool coarser than the rung below.
    //
    // A FRAME TAKES FOUR POINTS, and that number is about HANDS rather than about frames. A panel
    // point is not a screen pixel: the panel is 1920 wide and scales to the window, so on an
    // ordinary desktop one pixel of mouse travel is already more than one point - at a frame per
    // point the smallest movement a hand can make jumps past the frame it was aiming at, and a
    // thumb, whose smallest deliberate movement is tens of points, could not land on one at all.
    // Four points per frame is what puts a frame under a real hand. It is the reason this is worth
    // dragging rather than typing, and it is deliberately the SLOWEST rung here: crossing a level is
    // the timeline's job and the progress slider's, not this readout's.
    //
    // The two modifiers are the spread around it, and both already existed - UIUtils.Acceleration.
    // Shift's 4x restores exactly one frame per point at 60fps, which is coarse travel; Alt's 0.25
    // goes the other way to sixteen points per frame. A phone has neither, and wants neither: it
    // wants the rung that lands on a frame.
    //
    // The two constants move TOGETHER. Their ratio is what fixes the framerate at which the cap
    // starts binding (60), and that is the number every trade above is stated against.
    //
    // It is a static class rather than three lines inside FrameLabelField for the reason
    // ShapeMeshGraph's header records: a field driven by UI Toolkit's own dragger cannot be
    // exercised in EditMode at all, so the arithmetic has to sit where a test can reach it.

    /// <summary> How far one pointer drag moves the playhead. </summary>
    public static class FrameScrubMath
    {
        /// <summary> Panel points of drag that move the playhead by one second of level. </summary>
        public const float PointsPerSecond = 240f;

        /// <summary> The coarsest the drag may ever get, whatever the level's framerate - one frame
        /// per four points. </summary>
        public const float MaxFramesPerPoint = 0.25f;

        /// <summary> Frames one panel point of drag is worth at this framerate. An unusable
        /// framerate (a level not loaded yet) falls back to the cap. </summary>
        public static float FramesPerPoint(int framerate)
        {
            if (!FrameRules.IsValidFramerate(framerate)) return MaxFramesPerPoint;

            return Mathf.Min(framerate / PointsPerSecond, MaxFramesPerPoint);
        }

        // The remainder is CARRIED between moves rather than rounded away at each one, and at this
        // rate that is the whole mechanism rather than an edge case: every single move of a drag is
        // worth a quarter of a frame or less, so rounded per move a stroke would move nothing at
        // all, however far it went.

        /// <summary> Whole frames a drag of <paramref name="points"/> moves, carrying whatever is
        /// left under one frame in <paramref name="remainder"/> for the next call. </summary>
        public static int Step(float points, float framesPerPoint, ref float remainder)
        {
            var moved = points * framesPerPoint + remainder;
            if (float.IsNaN(moved) || float.IsInfinity(moved))
            {
                remainder = 0f;
                return 0;
            }

            // Truncation, not rounding: the fraction it drops is exactly what the remainder keeps,
            // so a stroke never gains or loses a frame at the boundary between two of its moves.
            var frames = (int)Mathf.Clamp(moved, -FrameRules.MaxFrameDuration, FrameRules.MaxFrameDuration);

            // Clamped as well, or a delta big enough to hit the line above would carry the whole of
            // its overflow into the next move and fire it again.
            remainder = Mathf.Clamp(moved - frames, -1f, 1f);
            return frames;
        }
    }
}
