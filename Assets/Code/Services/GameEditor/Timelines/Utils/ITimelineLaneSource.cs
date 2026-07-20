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
    }
}