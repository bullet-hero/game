using System.Collections.Generic;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> One marker as a timeline draws it: a frame plus its colour. Not the SDK Marker (a GLOBAL
    /// frame): the view converts via TimelineMarkerMath, keeping the drawer free of any frame-space branch.
    /// </summary>
    public readonly struct TimelineMarker
    {
        /// <summary> Frame in the OWNING timeline's own frame space, not necessarily a level frame. </summary>
        public readonly int Frame;
        /// <summary> The marker's authored color (Marker.Color4). </summary>
        public readonly Color Color;

        public TimelineMarker(int frame, Color color)
        {
            Frame = frame;
            Color = color;
        }
    }

    /// <summary> Data source for MarkersDrawer. Markers must be frame-ascending (up to
    /// LevelRules.MaxMarkerEvents) so the drawer stops at the first one past the viewport; editor operations
    /// keep GameEvents.Markers sorted, so views only preserve the order. </summary>
    public interface ITimelineMarkerSource
    {
        /// <summary> Bump on any change affecting what is drawn - frames, colors or the set itself.
        /// See ITimelineItemsSource.Version for the same mechanism. </summary>
        int MarkerVersion { get; }

        /// <summary> Frame-ascending, already converted into this timeline's own frame space and
        /// clipped to what it can show. Empty is normal (nothing bound, no markers in range). </summary>
        IReadOnlyList<TimelineMarker> Markers { get; }
    }
}
