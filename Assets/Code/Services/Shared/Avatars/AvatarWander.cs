using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // Waypoints, not a moving cursor: a cursor slower than the avatar is caught and left again every frame,
    // which restarts the stop squish - a jitter. A pure function of time, so it needs no state.

    /// <summary> A showcase walk inside a box: the waypoint to walk to at a moment, and when to dash to it.
    /// </summary>
    public static class AvatarWander
    {
        /// <summary> Seconds spent on one waypoint: walking there, then standing. </summary>
        public const double WaypointTime = 1.6;

        /// <summary> Every this many waypoints is reached by a dash instead of a walk. </summary>
        public const int DashEvery = 3;

        // The golden angle: each waypoint lands far from the last, never repeating a pattern.
        private const double GoldenAngle = 2.399963229728653;
        private const double MinReach = 0.55;
        private const double MaxReach = 0.95;

        /// <summary> Which waypoint is current at <paramref name="time"/>. </summary>
        public static long WaypointAt(double time) => (long)math.floor(time / WaypointTime);

        /// <summary> The waypoint to walk to at <paramref name="time"/>, inside the box of
        /// <paramref name="halfExtent"/> around zero. </summary>
        public static float2 Target(double time, float2 halfExtent)
        {
            var index = WaypointAt(time);
            var angle = index * GoldenAngle;
            var reach = index % 2 == 0 ? MaxReach : MinReach;
            return new float2((float)(math.cos(angle) * reach), (float)(math.sin(angle) * reach)) * halfExtent;
        }

        /// <summary> Whether a dash starts in <paramref name="previous"/> (exclusive) to
        /// <paramref name="time"/> (inclusive): when the walk moves on to a dashed waypoint. </summary>
        public static bool DashesBetween(double previous, double time)
        {
            var index = WaypointAt(time);
            return time > previous && index != WaypointAt(previous) && index % DashEvery == 0;
        }
    }
}