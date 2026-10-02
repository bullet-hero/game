using System;

namespace BH.Services.GameEditor.Models
{
    /// <summary> Which gesture a drag on a timeline performs. Mutually exclusive, one at a
    /// time, shared by every timeline (see TimelineToolModeService). </summary>
    public enum TimelineToolMode : byte
    {
        /// <summary> Click selects, drag moves the whole clip - what every timeline always did. </summary>
        Selection = 0,
        /// <summary> Drag the body to slip the content inside a stationary span, drag an edge to
        /// resize the span itself. </summary>
        Edges = 1,
        /// <summary> Click cuts the clip in two at the frame under the cursor. </summary>
        Scissors = 2,

        /// <summary> Drag draws a box over the frame/lane grid; on release everything the box
        /// touched is ADDED to the selection. The only tool acting on empty space rather than on
        /// the item under the cursor. </summary>
        Marquee = 3,
    }

    // ADDING A MODE CHANGES WHAT `All` MEANS, and every timeline answering `All` takes the new tool
    // the moment the flag is added - silently, since nothing has to be edited for that to happen. A
    // timeline that must NOT have one therefore spells its three (or four) flags out instead of
    // taking `All`, and so does TimelineToolShortcuts.SupportedBy's own fallback. Marquee was the
    // first mode this was true for, while Prefab Mode could select only ONE object; Prefab Mode
    // multiselect removed that, and the Prefab timeline takes `All` like the level one.

    /// <summary> Which of the four modes a given timeline can actually honour. </summary>
    [Flags]
    public enum TimelineToolModeMask : byte
    {
        None = 0,
        Selection = 1 << 0,
        Edges = 1 << 1,
        Scissors = 1 << 2,
        Marquee = 1 << 3,
        All = Selection | Edges | Scissors | Marquee,
    }

    /// <summary> Which edge of a clip an Edges gesture grabbed, or None for its body. </summary>
    public enum TimelineItemEdge : byte
    {
        None = 0,
        Start = 1,
        End = 2,
    }
}
