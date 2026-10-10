using BH.Services.GameEditor.Models;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> Shared by LocalTimelineView/EventsTimelineView so InspectorKeyView's prev/next buttons work
    /// across both (object/audio keys vs event keys, exclusive per KeyIdType). </summary>
    public interface ITimelineKeyNavigation
    {
        /// <summary> Finds the nearest existing keyframe sharing `current`'s lane, strictly before
        /// (direction &lt; 0) or after (direction &gt; 0) its frame. Returns false if `current`
        /// isn't currently shown here, or has no such neighbor. </summary>
        bool TryGetNeighborKey(KeyId current, int direction, out KeyId neighbor);

        /// <summary> Scrolls this timeline's viewport to center on `key`'s frame (horizontal) and
        /// lane (vertical). Returns false (no-op) if `key` isn't currently shown here. </summary>
        bool TryFocusKey(KeyId key);
    }
}
