using System.Collections.Generic;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// One marker as a timeline draws it: a frame plus the color the author gave it. Deliberately
    /// NOT the SDK Marker - a marker's frame is a GLOBAL level frame, and a timeline drawing in its
    /// own local frame space (LocalTimelineView) must convert before anything is positioned. Doing
    /// that conversion in the view (via TimelineMarkerMath) rather than in the drawer is what keeps
    /// the drawer free of any frame-space branch at all.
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

    /// <summary>
    /// Data source for MarkersDrawer, same shape as ITimelineItemsSource/ITimelineLaneSource: the
    /// view owns the data and rebuilds it, the drawer only paints what it is handed.
    ///
    /// Markers must be frame-ascending - the drawer walks the list and stops at the first one past
    /// the viewport instead of scanning all of it (a level may hold up to LevelRules.MaxMarkerEvents
    /// of them). Every editor operation on GameEvents.Markers keeps that list sorted, so the views
    /// only have to preserve the order they read it in.
    /// </summary>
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
