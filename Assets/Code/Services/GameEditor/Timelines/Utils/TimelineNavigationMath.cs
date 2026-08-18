using System.Collections.Generic;
using BH.Shared.Collections;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Timelines.Utils
{
    /// <summary> One of the four cones <see cref="TimelineNavigationMath"/> searches in - one per
    /// arrow key, named after the SCREEN direction (Up is the smaller lane). </summary>
    public enum TimelineDirection : byte
    {
        Up = 0,
        Down = 1,
        Left = 2,
        Right = 3,
    }

    // The shape of the search is a circle around the selected item's centre, cut into four by its
    // two diagonals: each arrow owns the 90 degree cone around its own axis, and the nearest centre
    // inside that cone wins. A diagonal belongs to BOTH of the cones it separates - an item sitting
    // exactly on one is reachable by either of the two presses rather than by neither, which is the
    // only tie-break that never leaves an item unreachable.
    //
    // Distance is measured in UNZOOMED PIXELS, never in frames and lanes: those are different units
    // (a level timeline is 20px per frame and 24px per lane), so comparing them raw would make "up"
    // mean a different angle on every timeline and change with the lane height. Zoom multiplies both
    // axes by the same scale, so it cancels out of every comparison here - the answer to "what is
    // above this" is the same at any zoom, which is what keeps a held arrow key predictable.

    /// <summary>
    /// Directional (arrow-key) navigation between timeline items: given what is selected and every
    /// item currently on the timeline, answers which item one arrow press should move to.
    /// </summary>
    public static class TimelineNavigationMath
    {
        /// <summary>
        /// The item one press of <paramref name="direction"/> lands on, or false if that cone is
        /// empty. <paramref name="origins"/> is the current selection (its own items are never
        /// targets); <paramref name="candidates"/> is everything the timeline draws.
        /// </summary>
        public static bool TryFindTarget(IReadOnlyList<TimelineItem> candidates,
            IReadOnlyList<TimelineItem> origins, TimelineDirection direction,
            float pixelsPerFrame, float laneHeight, out TimelineItem target)
        {
            target = default;
            if (candidates == null || candidates.Count == 0) return false;
            if (origins == null || origins.Count == 0) return false;
            if (pixelsPerFrame <= 0f || laneHeight <= 0f) return false;

            var axis = Axis(direction);
            var originCenter = ResolveOriginCenter(origins, axis, pixelsPerFrame, laneHeight);

            var found = false;
            var bestDistance = 0f;
            var bestOffset = 0f;

            for (var i = 0; i < candidates.Count; i++)
            {
                var candidate = candidates[i];
                if (IsOrigin(origins, candidate.Id)) continue;

                var delta = Center(candidate, pixelsPerFrame, laneHeight) - originCenter;
                if (!InCone(delta, direction)) continue;

                var distance = math.lengthsq(delta);
                var offset = math.abs(delta.y * axis.x - delta.x * axis.y); // gap across the axis

                if (found && !Better(distance, offset, candidate.Id, bestDistance, bestOffset, target.Id))
                    continue;

                found = true;
                bestDistance = distance;
                bestOffset = offset;
                target = candidate;
            }
            return found;
        }

        /// <summary> Centre of an item in unzoomed pixels - half a lane down, half a clip along.
        /// A keyframe point is a one-frame-wide item, so the same formula centres it too. </summary>
        public static float2 Center(in TimelineItem item, float pixelsPerFrame, float laneHeight)
        {
            return new float2((item.StartX + item.Width * 0.5f) * pixelsPerFrame,
                (item.Lane + 0.5f) * laneHeight);
        }

        // Navigating from a multi-selection walks from its LEADING edge - the selected item furthest
        // along the pressed direction. Picking any other one would step INTO the selection the author
        // can already see, and picking "the first" would depend on the order a HashSet happened to
        // enumerate in.
        private static float2 ResolveOriginCenter(IReadOnlyList<TimelineItem> origins, float2 axis,
            float pixelsPerFrame, float laneHeight)
        {
            var best = Center(origins[0], pixelsPerFrame, laneHeight);
            var bestProjection = math.dot(best, axis);
            var bestId = origins[0].Id;

            for (var i = 1; i < origins.Count; i++)
            {
                var center = Center(origins[i], pixelsPerFrame, laneHeight);
                var projection = math.dot(center, axis);
                if (projection < bestProjection) continue;
                if (projection == bestProjection && origins[i].Id >= bestId) continue;

                best = center;
                bestProjection = projection;
                bestId = origins[i].Id;
            }
            return best;
        }

        private static bool IsOrigin(IReadOnlyList<TimelineItem> origins, int id)
        {
            for (var i = 0; i < origins.Count; i++)
                if (origins[i].Id == id)
                    return true;
            return false;
        }

        private static bool InCone(float2 delta, TimelineDirection direction)
        {
            var x = math.abs(delta.x);
            var y = math.abs(delta.y);

            return direction switch
            {
                TimelineDirection.Up => delta.y < 0f && y >= x,
                TimelineDirection.Down => delta.y > 0f && y >= x,
                TimelineDirection.Left => delta.x < 0f && x >= y,
                TimelineDirection.Right => delta.x > 0f && x >= y,
                _ => false,
            };
        }

        /// <summary> Screen-space unit vector of an arrow - Y grows downwards, so Up is negative. </summary>
        private static float2 Axis(TimelineDirection direction)
        {
            return direction switch
            {
                TimelineDirection.Up => new float2(0f, -1f),
                TimelineDirection.Down => new float2(0f, 1f),
                TimelineDirection.Left => new float2(-1f, 0f),
                TimelineDirection.Right => new float2(1f, 0f),
                _ => float2.zero,
            };
        }

        // Nearest wins; the gap across the axis breaks a tie (the item more squarely in front of the
        // press), and the id breaks that one - two items can genuinely share a centre (a keyframe on
        // two stacked lanes at the same frame), and a navigation that picks a different one of them
        // per press is worse than one that always picks the same.
        private static bool Better(float distance, float offset, int id,
            float bestDistance, float bestOffset, int bestId)
        {
            if (distance != bestDistance) return distance < bestDistance;
            if (offset != bestOffset) return offset < bestOffset;
            return id < bestId;
        }
    }
}
