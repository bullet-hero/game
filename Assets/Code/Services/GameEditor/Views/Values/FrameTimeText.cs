using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Services.GameEditor.Views.Values
{
    // Time first, frame in brackets, as every inspector frame readout does; shared by FrameSpanView and
    // FrameKeyView so the two cannot spell it differently.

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
