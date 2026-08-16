using System.Collections.Generic;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// One grid line as a timeline draws it. Same split of responsibility as
    /// <see cref="TimelineMarker"/>: the frame here is already in the OWNING timeline's frame space,
    /// so the drawer never branches on whose space it is in.
    /// </summary>
    public readonly struct TimelineBeat
    {
        public readonly int Frame;

        /// <summary> First beat of a bar - drawn heavier, since that is what an author counts in. </summary>
        public readonly bool IsDownbeat;

        /// <summary> The owning segment's authored color, so several tempo sections stay tellable
        /// apart at a glance. </summary>
        public readonly Color Color;

        public TimelineBeat(int frame, bool isDownbeat, Color color)
        {
            Frame = frame;
            IsDownbeat = isDownbeat;
            Color = color;
        }
    }

    /// <summary>
    /// Data source for BeatGridDrawer, the beat-grid counterpart of
    /// <see cref="ITimelineMarkerSource"/>: the view collects the grid for the range it can show,
    /// the drawer only paints it.
    ///
    /// Frame-ascending, like markers, and for the same reason - the drawer stops at the first line
    /// past the viewport rather than scanning the whole list. Unlike markers, the list is not the
    /// level's own data but something derived per redraw (BeatMath), so it is normal for it to be
    /// rebuilt whenever the visible range changes.
    /// </summary>
    public interface ITimelineBeatSource
    {
        /// <summary> Bump on any change affecting what is drawn - the segments themselves, the
        /// division, or whether the grid is shown at all. </summary>
        int BeatVersion { get; }

        /// <summary> Frame-ascending, in this timeline's own frame space. Empty is the ordinary case
        /// for a level with no tempo map. </summary>
        IReadOnlyList<TimelineBeat> Beats { get; }
    }
}
