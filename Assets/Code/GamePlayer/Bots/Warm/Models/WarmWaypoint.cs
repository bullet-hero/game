using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // A route is waypoints in level TIME, not an input sequence: inputs replay bit for bit but only at
    // their recorded delta time and cannot be repaired locally. The position is WORLD space, not a cell:
    // the camera moves between slots, so a cell index means a different place in each.

    /// <summary> One point of a baked route: be here, at this level frame. </summary>
    public readonly struct WarmWaypoint
    {
        /// <summary> The level frame this point is for. </summary>
        public readonly int Frame;

        /// <summary> Where to be, in world space. </summary>
        public readonly float2 Position;

        // The flag belongs to the slot that LEAVES this point: that makes the follower's lookup stateless
        // (the frame-to-waypoint division lands on the point a frame is leaving).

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
