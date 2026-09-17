using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // THE PRODUCT OF A BAKE, AND THE ONLY PART OF IT THAT OUTLIVES ONE. The grids the plan was
    // relaxed over are tens of megabytes and are dropped the moment the route is final; this is a few
    // hundred kilobytes and lives for the run.
    //
    // THAT IS A DELIBERATE DEPARTURE from the discipline the reflex bot's lookahead states in its own
    // header - take memory lazily and never give it back. That rule is right for a ring of thirty
    // grids reused every tick; it is wrong for thousands of them used exactly once, where holding
    // them for the session would cost more than the whole rest of the game.
    //
    // THE WAYPOINTS ARE UNIFORMLY STRIDED, which is what makes the lookup O(1) rather than a search.
    // A repair pass rewrites positions in place and never changes which frames exist, so that
    // property holds for the life of the route - and the follower, which runs every frame of every
    // playthrough, never pays for the fact that the middle of the route was re-planned three times.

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

        // INTERPOLATED, NOT STEPPED, and that is what the avatar's own chase needs of it. A target
        // that jumped a whole slot at a time would have the avatar sprinting at each new point and
        // stopping dead on it - the plan says where to be at the ENDS of a slot, and the straight line
        // between them is the only reading of it the avatar can actually walk. A DASHED leg is the one
        // exception and WarmMath.RouteTarget owns it: the dash is scaled to the distance the cursor
        // asks for, so a paced target is no dash at all.
        //
        // PAST EITHER END IT CLAMPS rather than failing. Before the first waypoint the level has not
        // started moving anything; past the last one there is nothing left to dodge. Standing still at
        // the nearest planned point is correct in both cases and needs no separate branch anywhere
        // above.

        /// <summary> Where the avatar should be at a level frame. False when there is no route. </summary>
        public bool TryGetPosition(int frame, out float2 position)
        {
            position = float2.zero;
            if (_waypoints.Length == 0) return false;

            // STRICTLY BEFORE, because the route's OWN first frame is a leg like any other and the
            // dash rule lives on the leg. Clamping it to the first waypoint answers "stand on
            // yourself" for the one frame a dash flagged there would be launched on, which is the one
            // frame that decides whether it is launched at all.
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

        // THIS SIDE IS STATELESS, AND THAT IS THE POINT. It answers "is the dash being spent
        // across this level frame" out of the route alone, so the same route can be followed twice -
        // a restart, an Editor round trip - with nothing to reset. What it does NOT do is debounce:
        // a follower asked twice for one level frame, which happens on every display running faster
        // than the level, would fire two dashes off one flag. Turning a span into an edge is the
        // FOLLOWER's job, because only the follower knows which frames it has already answered.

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