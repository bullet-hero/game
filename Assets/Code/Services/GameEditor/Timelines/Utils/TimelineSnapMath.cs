using System.Collections.Generic;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    // The threshold is in PIXELS, never frames (a frame radius pulls from half a screen away when zoomed
    // out), as GizmosOverlayService's constant on-screen handle size.

    // Collect, then SEAL: append-and-sort-once is O(N log N), where a sorted Insert per candidate is
    // quadratic and was paid at the start of every drag. An unsealed list makes TrySnap's binary search
    // answer wrongly and silently; BaseTimelineView.RebuildSnapCandidates is the ONE builder and seals.

    /// <summary> Pure snapping math for timeline drags: the nearest candidate frame within a screen-space
    /// radius. Candidates are COLLECTED with <see cref="AddCandidate"/>, then SEALED with <see cref="Seal"/>
    /// before <see cref="TrySnap"/> reads them. </summary>
    public static class TimelineSnapMath
    {
        /// <summary> Appends one candidate. Order and duplicates are <see cref="Seal"/>'s problem. </summary>
        public static void AddCandidate(List<int> buffer, int frame) => buffer.Add(frame);

        /// <summary> Sorts and de-duplicates a collected list in place, making it usable by
        /// <see cref="TrySnap"/>. </summary>
        public static void Seal(List<int> buffer)
        {
            if (buffer.Count < 2) return;

            buffer.Sort();

            // Compact in place rather than through Distinct().ToList() - this runs on every gesture
            // start over a list the size of the level, and the allocation is the point being avoided.
            var write = 1;
            for (var read = 1; read < buffer.Count; read++)
            {
                if (buffer[read] == buffer[write - 1]) continue;
                buffer[write++] = buffer[read];
            }
            buffer.RemoveRange(write, buffer.Count - write);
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

        /// <summary> A span moved as a whole: both edges compete for the magnet and the closer wins; returns
        /// the snapped START. Snapping only the start would stop a clip whose end sits on a neighbour's
        /// start butting against it. </summary>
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
