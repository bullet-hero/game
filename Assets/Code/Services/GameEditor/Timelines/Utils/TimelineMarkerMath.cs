using System.Collections.Generic;
using BH.SDK.Models.Events;
using BH.SDK.Models.Primitives;
using UnityEngine;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary>
    /// Turns the level's global markers into what one timeline can draw. Lives outside the views
    /// for the reason ShapeMeshGraph/KeySelectionGrouping do: logic inside a VisualElement or a
    /// panel-bound view is untestable in EditMode by construction (Tests/TimelineMarkerMathTests).
    /// </summary>
    public static class TimelineMarkerMath
    {
        /// <summary> Global markers, unchanged - for every timeline whose frame space IS the level's
        /// (LevelTimelineView/AudioTimelineView). </summary>
        public static void CollectGlobal(IReadOnlyList<Marker> source, List<TimelineMarker> destination)
        {
            destination.Clear();
            if (source == null) return;

            for (var i = 0; i < source.Count; i++)
            {
                var marker = source[i];
                if (marker == null) continue;
                destination.Add(new TimelineMarker(marker.Frame, ToColor(marker)));
            }
        }

        /// <summary> Global markers rebased into a bound thing's own local frame space, dropping
        /// every marker outside its span - a LocalTimelineView shows one object's/track's lifetime,
        /// so a marker it can't reach isn't clipped off-screen, it doesn't exist there. </summary>
        public static void CollectLocal(IReadOnlyList<Marker> source, in FrameSpan span,
            List<TimelineMarker> destination)
        {
            destination.Clear();
            if (source == null) return;

            for (var i = 0; i < source.Count; i++)
            {
                var marker = source[i];
                if (marker == null) continue;

                // Contains is half-open ([StartFrame, EndFrame)), which is exactly the range the
                // local timeline draws - and it also guards ToLocalFrame against a negative result.
                if (!span.Contains(marker.Frame)) continue;
                destination.Add(new TimelineMarker(span.ToLocalFrame(marker.Frame), ToColor(marker)));
            }
        }

        private static Color ToColor(Marker marker)
        {
            var color4 = marker.Color4;
            return color4 == null
                ? Color.white
                : new Color(color4.R, color4.G, color4.B, color4.A);
        }
    }
}
