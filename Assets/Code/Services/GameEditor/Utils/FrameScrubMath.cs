using BH.SDK.Rules;
using UnityEngine;

namespace BH.Services.GameEditor.Utils
{
    // How far a drag moves the playhead depends on the LEVEL'S FRAMERATE only, never the dragged value
    // (Unity's sensitivity skipped frames past 1111). A rate in TIME: PointsPerSecond points = one second,
    // capped by MaxFramesPerPoint. A frame takes four points (a hand's reach). Docs/Editor/EDITOR_VIEWS.md.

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

        // The remainder is CARRIED between moves: each move is worth a quarter frame or less, so rounding per
        // move would move nothing however far the stroke went.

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
