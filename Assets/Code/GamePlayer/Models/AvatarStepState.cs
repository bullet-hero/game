using Unity.Mathematics;

namespace BH.GamePlayer.Models
{
    // EVERYTHING ABOUT THE AVATAR ONE STEP NEEDS, AND NOTHING ABOUT HOW IT LOOKS. The windows arrive
    // already resolved (InDash, InDamage) rather than as the timestamps they are computed from,
    // because who owns the clock differs between the two callers: the game asks a live
    // AvatarController, the warm bot's verifier advances its own frame counter.

    /// <summary> The avatar's movement state going into one frame. </summary>
    public readonly struct AvatarStepState
    {
        /// <summary> Where it stands now. </summary>
        public readonly float2 Position;

        /// <summary> The facing it falls back to with no input - already snapped to a quarter turn. </summary>
        public readonly float IdleAngle;

        /// <summary> Inside the dash's movement window. </summary>
        public readonly bool InDash;

        /// <summary> Inside the uncontrolled knockback window, which outranks the dash. </summary>
        public readonly bool InDamage;

        /// <summary> Whether the dash was launched with a direction, rather than from a standstill. </summary>
        public readonly bool InitialDashHasMove;

        /// <summary> The direction the current dash was launched with; unit, or zero. </summary>
        public readonly float2 DashDirection;

        /// <summary> The way the last hit shoved it; unit. </summary>
        public readonly float2 KnockoutDirection;

        public AvatarStepState(float2 position, float idleAngle, bool inDash, bool inDamage,
            bool initialDashHasMove, float2 dashDirection, float2 knockoutDirection)
        {
            Position = position;
            IdleAngle = idleAngle;
            InDash = inDash;
            InDamage = inDamage;
            InitialDashHasMove = initialDashHasMove;
            DashDirection = dashDirection;
            KnockoutDirection = knockoutDirection;
        }

        /// <summary> The same state standing somewhere else - what a replay advances between frames. </summary>
        public AvatarStepState At(float2 position) => new(position, IdleAngle, InDash, InDamage,
            InitialDashHasMove, DashDirection, KnockoutDirection);
    }
}
