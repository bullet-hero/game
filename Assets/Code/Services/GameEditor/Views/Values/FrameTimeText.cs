using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Services.GameEditor.Views.Values
{
    // Time first, frame in brackets - the same order every frame readout in the inspector uses,
    // since the question an author asks of a global frame is "where in the song", and the number is
    // the technical follow-up. Shared by FrameSpanView and FrameKeyView so the two can never drift
    // into spelling the same thing two ways.

    /// <summary> Formats a frame as the inspector spells it: "MM:SS.FF (frame)". </summary>
    public static class FrameTimeText
    {
        /// <summary> Falls back to the bare frame number when no usable framerate is available -
        /// a view built without a level (every test that constructs one) still reads correctly. </summary>
        public static string Format(int frame, int framerate)
        {
            if (!FrameRules.IsValidFramerate(framerate) || !FrameRules.IsValidFrame(frame))
                return frame.ToString();

            return $"{FrameUtils.ToTimeText(frame, framerate)} ({frame})";
        }
    }
}
