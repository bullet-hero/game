using BH.Shared.Collections;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Data source for the items drawer. Version drives refresh: diff by Id misses data mutations,
    /// so ANY display-affecting change must change Version. The source does NOT update TimelineSegmentTree
    /// geometry; the data owner does (RemoveTimelineItem + AddTimelineItem). </summary>
    public interface ITimelineItemsSource
    {
        int Version { get; }
        bool TryGetItem(int id, out TimelineItem item);
        /// <summary> Display text of the element; null/empty - element without text. </summary>
        string GetItemText(int id);
        /// <summary> Optional per-item background tint override (drawn on top of the template's own
        /// USS styling), or null to leave the template's default untouched. LevelTimelineView's
        /// only current use: marking clips that came from a placed prefab instance - every other
        /// timeline returns null unconditionally. </summary>
        Color? GetItemTint(int id) => null;
    }
}