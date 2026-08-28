using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // A ROUTE IS WAYPOINTS IN LEVEL TIME, AND THE ALTERNATIVE WAS REJECTED FOR ONE REASON. A
    // sequence of inputs is the honest form - it is exactly what the bot contract emits, and it
    // replays bit for bit - but only at the delta time it was recorded at, and it cannot be repaired
    // locally: change one frame and every frame after it drifts. A waypoint is a claim about WHERE
    // the avatar should be at a level frame, which survives a change of framerate, a change of
    // playback speed, and a repair pass rewriting the middle of the route without touching either end.
    //
    // THE POSITION IS WORLD SPACE, NOT A CELL. The camera moves between slots, so a cell index means
    // a different place in every one of them; resolving to world at bake time is what stops the
    // follower drifting with a camera the plan already accounted for.

    /// <summary> One point of a baked route: be here, at this level frame. </summary>
    public readonly struct WarmWaypoint
    {
        /// <summary> The level frame this point is for. </summary>
        public readonly int Frame;

        /// <summary> Where to be, in world space. </summary>
        public readonly float2 Position;

        // THE FLAG BELONGS TO THE SLOT THAT LEAVES THIS POINT, not to the one that arrives at it,
        // and the direction matters because it is what makes the follower's lookup stateless: the
        // frame-to-waypoint division already lands on the point a frame is leaving, so asking that
        // point whether it is dashing needs no second index and no memory of what was consumed.

        /// <summary> Whether the dash is spent travelling FROM this point to the next. Set by the
        /// forward walk, which both the first trace and every repair hypothesis run - see
        /// <see cref="WarmBotSettings"/> for why the cost field itself stays walk-only. </summary>
        public readonly bool Dash;

        public WarmWaypoint(int frame, float2 position, bool dash = false)
        {
            Frame = frame;
            Position = position;
            Dash = dash;
        }

        /// <summary> The same point with the dash flag decided. </summary>
        public WarmWaypoint WithDash(bool dash) => new(Frame, Position, dash);
    }
}
