namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Source of lane labels for the vertical panel. Version semantics - as above. </summary>
    public interface ITimelineLaneSource
    {
        int Version { get; }
        string GetLaneText(int lane);

        /// <summary> True for a group-header/spacer lane (no track of its own - see
        /// EventsTimelineView) - LaneTextDrawer uses this to pick its optional header template,
        /// LaneLinesDrawer uses it to skip drawing a center/boundary line through that lane.
        /// Default false: Global/Local/AudioTimelineView have no such lanes. </summary>
        bool IsHeaderLane(int lane) => false;

        // A lane label is a NAME or a NUMBER, wanting opposite alignments (a name hangs off the left gutter
        // and truncates, a number is a column). Asked of the SOURCE: it follows from what the lane IS, and
        // the drawer's one Config is serialized (Drawers/CLAUDE.md, "A lane label is a name or a number").

        /// <summary> True when this source's lane labels are numbers, so they are centred in the
        /// gutter instead of aligned to its left edge. Default false: a name-bearing timeline
        /// (Local, Events, Beat) reads from the left. </summary>
        bool CenterLaneText => false;
    }
}