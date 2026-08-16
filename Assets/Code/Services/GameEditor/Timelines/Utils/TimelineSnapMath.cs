using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // The threshold is measured in PIXELS, never in frames. A frame-based radius pulls from half a
    // screen away when zoomed out and is unreachable when zoomed in, so what the author feels as
    // "the magnet" would change with every zoom step. Same principle as the gizmo overlay keeping
    // constant on-screen handle size (GizmosOverlayService's sizeMultiplier).

    /// <summary>
    /// Pure snapping math for timeline drags: pick the nearest candidate frame within a
    /// screen-space radius. Candidate lists are kept sorted so the search is a binary one - a level
    /// timeline collects two candidates per clip plus every marker.
    /// </summary>
    public static class TimelineSnapMath
    {
        /// <summary> Sorted, de-duplicated insert. Keeps the list usable by <see cref="TrySnap"/>. </summary>
        public static void AddCandidate(List<int> sorted, int frame)
        {
            var index = sorted.BinarySearch(frame);
            if (index >= 0) return; // already there
            sorted.Insert(~index, frame);
        }

        /// <summary>
        /// Nearest candidate to <paramref name="desiredFrame"/> within <paramref name="thresholdPx"/>
        /// on screen. <paramref name="frameWidth"/> is pixels per frame at the current zoom
        /// (pixelsPerFrame * scale).
        /// </summary>
        public static bool TrySnap(float desiredFrame, IReadOnlyList<int> sortedCandidates,
            float frameWidth, float thresholdPx, out int snapped)
        {
            snapped = (int)math.round(desiredFrame);
            if (sortedCandidates == null || sortedCandidates.Count == 0) return false;
            if (frameWidth <= 0f || thresholdPx <= 0f) return false;

            var thresholdFrames = thresholdPx / frameWidth;

            var low = 0;
            var high = sortedCandidates.Count - 1;
            while (low < high)
            {
                var middle = (low + high) >> 1;
                if (sortedCandidates[middle] < desiredFrame) low = middle + 1;
                else high = middle;
            }

            // low is the first candidate at or past the target; its predecessor is the other one
            // that can win, and no third candidate can be closer.
            var best = -1;
            var bestDistance = float.MaxValue;
            for (var i = math.max(0, low - 1); i <= math.min(sortedCandidates.Count - 1, low); i++)
            {
                var distance = math.abs(sortedCandidates[i] - desiredFrame);
                if (distance >= bestDistance) continue;
                bestDistance = distance;
                best = i;
            }

            if (best < 0 || bestDistance > thresholdFrames) return false;

            snapped = sortedCandidates[best];
            return true;
        }

        /// <summary>
        /// A span being moved as a whole: both of its edges compete for the magnet and the closer
        /// one wins. Returns the snapped START frame. Snapping only the start would make a clip
        /// whose end sits on a neighbour's start refuse to butt up against it.
        /// </summary>
        public static bool TrySnapSpan(float desiredStart, int duration, IReadOnlyList<int> sortedCandidates,
            float frameWidth, float thresholdPx, out int snappedStart)
        {
            snappedStart = (int)math.round(desiredStart);

            var hasStart = TrySnap(desiredStart, sortedCandidates, frameWidth, thresholdPx, out var startHit);
            var hasEnd = TrySnap(desiredStart + duration, sortedCandidates, frameWidth, thresholdPx, out var endHit);

            if (!hasStart && !hasEnd) return false;
            if (!hasEnd)
            {
                snappedStart = startHit;
                return true;
            }
            if (!hasStart)
            {
                snappedStart = endHit - duration;
                return true;
            }

            var startDistance = math.abs(startHit - desiredStart);
            var endDistance = math.abs(endHit - (desiredStart + duration));
            snappedStart = startDistance <= endDistance ? startHit : endHit - duration;
            return true;
        }
    }
}
