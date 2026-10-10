using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // The only part of a bake that outlives it (hundreds of KB, against tens of MB of grids). It is not
    // taken lazily and kept like the reflex ring: thousands of grids used once. Waypoints are
    // UNIFORMLY STRIDED for an O(1) lookup, and repair rewrites positions in place, never which frames exist.

    /// <summary> A route baked before the run: where to be, at every planning frame of the level. </summary>
    public sealed class WarmRoute
    {
        private readonly WarmWaypoint[] _waypoints;

        public WarmRoute(WarmWaypoint[] waypoints, int stride, WarmBakeKey key, WarmBakeReport report)
        {
            _waypoints = waypoints ?? System.Array.Empty<WarmWaypoint>();
            Stride = math.max(stride, 1);
            Key = key;
            Report = report;
        }

        /// <summary> Frames between two waypoints. </summary>
        public int Stride { get; }

        /// <summary> Which run this route was baked for. </summary>
        public WarmBakeKey Key { get; }

        /// <summary> What the bake did and what it is willing to claim. </summary>
        public WarmBakeReport Report { get; }

        /// <summary> How many points it holds. </summary>
        public int Count => _waypoints.Length;

        /// <summary> Whether there is anything to follow at all. </summary>
        public bool IsEmpty => _waypoints.Length == 0;

        /// <summary> The point at an index, for a repair pass and for tests. </summary>
        public WarmWaypoint this[int index] => _waypoints[index];

        /// <summary> Replaces one point. Only a repair pass does this, and only before the route is
        /// handed to a follower. </summary>
        public void Set(int index, in WarmWaypoint waypoint) => _waypoints[index] = waypoint;

        // Interpolated, not stepped: a target jumping a slot at a time would have the avatar sprint and
        // stop dead. Clamps past either end (nothing to dodge). A DASHED leg is WarmMath.RouteTarget's.

        /// <summary> Where the avatar should be at a level frame. False when there is no route. </summary>
        public bool TryGetPosition(int frame, out float2 position)
        {
            position = float2.zero;
            if (_waypoints.Length == 0) return false;

            // STRICTLY BEFORE: the route's first frame is a leg like any other and carries the dash rule;
            // clamping it would answer "stand on yourself" on the frame a dash is launched on.
            if (_waypoints.Length == 1 || frame < _waypoints[0].Frame)
            {
                position = _waypoints[0].Position;
                return true;
            }

            var last = _waypoints.Length - 1;
            if (frame >= _waypoints[last].Frame)
            {
                position = _waypoints[last].Position;
                return true;
            }

            var index = math.clamp((frame - _waypoints[0].Frame) / Stride, 0, last - 1);
            var from = _waypoints[index];
            var to = _waypoints[index + 1];

            position = WarmMath.RouteTarget(from.Position, to.Position, from.Frame, to.Frame,
                frame, from.Dash);
            return true;
        }

        // Stateless: answers from the route alone, so a restart needs no reset. It does NOT debounce; the
        // follower turns a span into an edge, since only it knows which frames it has answered.

        /// <summary> Whether the dash is spent travelling across this level frame. </summary>
        public bool IsDashing(int frame)
        {
            var index = IndexOfFrame(frame);
            return index >= 0 && _waypoints[index].Dash;
        }

        /// <summary> Which waypoint a level frame falls on or after. </summary>
        public int IndexOfFrame(int frame)
        {
            if (_waypoints.Length == 0) return -1;
            return math.clamp((frame - _waypoints[0].Frame) / Stride, 0, _waypoints.Length - 1);
        }
    }
}