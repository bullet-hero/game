using System;

namespace BH.Services.GameEditor.Models
{
    /// <summary> Which gesture a drag on a timeline clip performs. Mutually exclusive, one at a
    /// time, shared by every timeline (see TimelineToolModeService). </summary>
    public enum TimelineToolMode : byte
    {
        /// <summary> Click selects, drag moves the whole clip - what every timeline always did. </summary>
        Selection = 0,
        /// <summary> Drag the body to slip the content inside a stationary span, drag an edge to
        /// resize the span itself. </summary>
        Trim = 1,
        /// <summary> Click cuts the clip in two at the frame under the cursor. </summary>
        Blade = 2,
    }

    /// <summary> Which of the three modes a given timeline can actually honour. </summary>
    [Flags]
    public enum TimelineToolModeMask : byte
    {
        None = 0,
        Selection = 1 << 0,
        Trim = 1 << 1,
        Blade = 1 << 2,
        All = Selection | Trim | Blade,
    }

    /// <summary> Which edge of a clip a Trim gesture grabbed, or None for its body. </summary>
    public enum TimelineItemEdge : byte
    {
        None = 0,
        Start = 1,
        End = 2,
    }
}
