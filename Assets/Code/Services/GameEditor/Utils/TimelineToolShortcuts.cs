using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Utils
{
    // WHICH TIMELINE A TOOL SHORTCUT IS ASKING ABOUT, and whether that timeline can answer. The
    // tool is per-timeline (TimelineToolModeService), so this file answers BOTH halves of "which
    // one": ScopeOf names the slot the press writes into, SupportedBy says whether it may.
    // WHICH tools exist is per timeline for reasons that have not changed: the Local timeline
    // draws keyframe POINTS, which have no span to trim and nothing to cut in half, and the Prefab
    // timeline has one highlight rather than a selection, so a box over its clips has nothing to
    // report.
    //
    // THE BEAT WINDOW'S STRIP IS NOT ADDRESSABLE FROM HERE, and that is the one thing the split
    // cost: the shortcuts are polled off the keyboard against the bottom TAB, and that window is
    // not in the TabView. Its tools are chosen with its own five buttons, which is where an author
    // inside that window is already looking.
    //
    // THE UNSUPPORTED PRESS DOES NOTHING - it does not fall back to Selection, which is the whole
    // point of asking here rather than letting TimelineToolModeService.SetMode take it. That
    // fallback exists for DRAWING (Resolve, which leaves the stored mode alone and reports
    // Selection to a timeline that cannot honour it); writing it back through a shortcut would
    // leave the Local tab holding a tool it cannot perform.
    //
    // A closed bottom panel is the same answer for the same reason: there is no timeline on screen
    // to take the press, and the shortcuts are polled without focus, so every one of them would
    // otherwise be live while the author is looking at something else entirely.

    /// <summary> Whether a timeline tool shortcut may act on the tab currently up. </summary>
    public static class TimelineToolShortcuts
    {
        /// <summary> The slot one tab's own tool lives in. The one place the panel's tabs and
        /// the tool scopes are mapped onto each other. </summary>
        public static TimelineToolScope ScopeOf(BottomPanelTab tab) => tab switch
        {
            BottomPanelTab.Local => TimelineToolScope.Local,
            BottomPanelTab.Audio => TimelineToolScope.Audio,
            BottomPanelTab.Events => TimelineToolScope.Events,
            BottomPanelTab.Prefab => TimelineToolScope.Prefab,
            _ => TimelineToolScope.Level,
        };

        /// <summary> The tools the timeline on this tab offers. </summary>
        public static TimelineToolModeMask SupportedBy(BottomPanelTab tab) => tab switch
        {
            // Keyframe points: no span, so neither Edges nor Scissors has anything to act on. Marquee
            // needs none - it SELECTS rather than edits - and this is the tab it earns the most on,
            // frames by tracks being a grid where forty keys currently cost forty clicks.
            BottomPanelTab.Local => TimelineToolModeMask.Selection | TimelineToolModeMask.Marquee,
            _ => TimelineToolModeMask.All,
        };

        /// <summary> Whether pressing <paramref name="mode"/> right now should change the tool. </summary>
        public static bool CanApply(BottomPanelTab tab, bool bottomPanelOpen, TimelineToolMode mode)
            => bottomPanelOpen && (SupportedBy(tab) & MaskOf(mode)) != 0;

        // THE TWO TOGGLES ARE NOT TOOLS, so they get their own answers rather than a fifth and
        // sixth flag in the mask. The magnet is GLOBAL state (TimelineToolModeService keeps one
        // copy for the whole editor) and every tab carries its button, so the only question left
        // is whether a timeline is on screen at all. Folding is the opposite: only the two tabs
        // drawing an object TREE have anything to fold, and the Beat window's own strip is out of
        // reach here for the same reason the tools are.

        /// <summary> Whether the magnet key should act right now. </summary>
        public static bool CanSnap(bool bottomPanelOpen) => bottomPanelOpen;

        /// <summary> Whether the fold key should act on this tab. </summary>
        public static bool CanCycleFolding(BottomPanelTab tab, bool bottomPanelOpen)
            => bottomPanelOpen && tab is BottomPanelTab.Level or BottomPanelTab.Prefab;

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
