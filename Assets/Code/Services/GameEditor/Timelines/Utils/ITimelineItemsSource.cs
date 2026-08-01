using BH.Shared.Collections;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Data source for the timeline items drawer.
    ///
    /// Version is the key to updating what has already been drawn: diff by Id does not detect data mutations
    /// (text changed, clip stretched), so ANY change that affects display
    /// must change Version. The drawer compares the version with the stored one and, if they differ,
    /// updates the text/sizes of all living elements in a single Draw.
    ///
    /// NB: the source does NOT update geometry in TimelineSegmentTree — the data owner does that
    /// (RemoveTimelineItem + AddTimelineItem). Version is only responsible for visual refresh.
    /// </summary>
    public interface ITimelineItemsSource
    {
        int Version { get; }
        bool TryGetItem(int id, out TimelineItem item);
        /// <summary> Display text of the element; null/empty — element without text. </summary>
        string GetItemText(int id);
        /// <summary> Optional per-item background tint override (drawn on top of the template's own
        /// USS styling), or null to leave the template's default untouched. GlobalTimelineView's
        /// only current use: marking clips that came from a placed prefab instance - every other
        /// timeline returns null unconditionally. </summary>
        Color? GetItemTint(int id) => null;
    }
}