namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Source of lane labels for the vertical panel. Version semantics — as above. </summary>
    public interface ITimelineLaneSource
    {
        int Version { get; }
        string GetLaneText(int lane);

        /// <summary> True for a group-header/spacer lane (no track of its own - see
        /// EventsTimelineView) - LaneTextDrawer uses this to pick its optional header template,
        /// LaneLinesDrawer uses it to skip drawing a center/boundary line through that lane.
        /// Default false: Global/Local/AudioTimelineView have no such lanes. </summary>
        bool IsHeaderLane(int lane) => false;

        // A LANE LABEL IS EITHER A NAME OR A NUMBER, and the two want opposite alignments. A track
        // name ("PostProcessing.Bloom", an audio track's own title) is read from its left edge and
        // truncates on the right, so it hangs off the panel's left gutter like every other list in
        // this editor. A layer number is one or two glyphs in a column of its own, and left-aligned
        // it reads as a ragged edge rather than as a scale.
        //
        // It is asked of the SOURCE rather than configured on the drawer because it follows from
        // what the lane IS, and the drawer serves five timelines out of one Config that lives in a
        // serialized asset - where a new field reads back as its zero.

        /// <summary> True when this source's lane labels are numbers, so they are centred in the
        /// gutter instead of aligned to its left edge. Default false: a name-bearing timeline
        /// (Local, Events, Beat) reads from the left. </summary>
        bool CenterLaneText => false;
    }
}