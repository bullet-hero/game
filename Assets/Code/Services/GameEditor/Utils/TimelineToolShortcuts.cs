using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Utils
{
    // WHICH TIMELINE A TOOL SHORTCUT IS ASKING ABOUT, and whether that timeline can answer. The tool
    // itself is global (see TimelineToolModeService's header - only one tab is visible at a time, so
    // a per-tab tool would change silently under the cursor), but WHICH tools exist is per timeline:
    // the Local timeline draws keyframe POINTS, which have no span to trim and nothing to cut in
    // half, and the Prefab timeline has one highlight rather than a selection, so a box over its
    // clips has nothing to report.
    //
    // THE UNSUPPORTED PRESS DOES NOTHING - it does not fall back to Selection, which is the whole
    // point of asking here rather than letting TimelineToolModeService.SetMode take it. That
    // fallback exists for DRAWING (Resolve, which leaves ActiveMode alone and reports Selection to a
    // timeline that cannot honour it); writing it back through a shortcut would let a press on the
    // Local tab overwrite the tool the author picked for the Level tab, which is the one piece of
    // state this service keeps for the session.
    //
    // A closed bottom panel is the same answer for the same reason: there is no timeline on screen
    // to take the press, and the shortcuts are polled without focus, so every one of them would
    // otherwise be live while the author is looking at something else entirely.

    /// <summary> Whether a timeline tool shortcut may act on the tab currently up. </summary>
    public static class TimelineToolShortcuts
    {
        /// <summary> The tools the timeline on this tab offers. </summary>
        public static TimelineToolModeMask SupportedBy(BottomPanelTab tab) => tab switch
        {
            // Keyframe points: no span, so neither Edges nor Scissors has anything to act on. Marquee
            // needs none - it SELECTS rather than edits - and this is the tab it earns the most on,
            // frames by tracks being a grid where forty keys currently cost forty clicks.
            BottomPanelTab.Local => TimelineToolModeMask.Selection | TimelineToolModeMask.Marquee,
            // Spelled out rather than taking `All`: the Prefab timeline highlights exactly ONE
            // object at a time, so a box catching ten has no result to report. Taking `All` would
            // have handed it the tool the moment the flag existed.
            BottomPanelTab.Prefab => TimelineToolModeMask.Selection | TimelineToolModeMask.Edges
                | TimelineToolModeMask.Scissors,
            _ => TimelineToolModeMask.All,
        };

        /// <summary> Whether pressing <paramref name="mode"/> right now should change the tool. </summary>
        public static bool CanApply(BottomPanelTab tab, bool bottomPanelOpen, TimelineToolMode mode)
            => bottomPanelOpen && (SupportedBy(tab) & MaskOf(mode)) != 0;

        /// <summary> One mode as the flag the masks are written in. </summary>
        public static TimelineToolModeMask MaskOf(TimelineToolMode mode) => mode switch
        {
            TimelineToolMode.Edges => TimelineToolModeMask.Edges,
            TimelineToolMode.Scissors => TimelineToolModeMask.Scissors,
            TimelineToolMode.Marquee => TimelineToolModeMask.Marquee,
            _ => TimelineToolModeMask.Selection,
        };
    }
}
