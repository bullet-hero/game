using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;

namespace BH.Services.GameEditor.Utils
{
    // Which timeline a tool shortcut asks about, and whether it can answer: ScopeOf names the slot,
    // SupportedBy says whether it may. An UNSUPPORTED press does NOTHING (no fallback to Selection, which is
    // for drawing); a closed bottom panel answers alike. The Beat strip is not in the TabView.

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

        // The two toggles are not tools: the magnet is GLOBAL state with a button on every tab, so only "is a
        // timeline on screen" matters; folding applies to the two object-TREE tabs only.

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
