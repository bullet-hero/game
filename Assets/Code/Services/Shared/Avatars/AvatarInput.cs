using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // What one frame of control resolves to: a cursor to chase (Absolute and Relative) or a bare direction
    // (Direction). The avatar never learns the device. The chase is deliberate, not a snap.

    /// <summary>
    /// One frame of avatar control: a cursor to chase, or a direction to move in.
    /// </summary>
    public readonly struct AvatarInput
    {
        /// <summary>True in cursor modes: <see cref="Target"/> is meaningful and
        /// <see cref="Direction"/> is not.</summary>
        public readonly bool HasTarget;

        /// <summary>World-space point the avatar drives towards.</summary>
        public readonly float2 Target;

        /// <summary>Movement direction in Direction mode; normalized, or zero for "no input".</summary>
        public readonly float2 Direction;

        /// <summary>A dash was requested this frame.</summary>
        public readonly bool DashPressed;

        private AvatarInput(bool hasTarget, float2 target, float2 direction, bool dashPressed)
        {
            HasTarget = hasTarget;
            Target = target;
            Direction = direction;
            DashPressed = dashPressed;
        }

        public static AvatarInput None => default;

        public static AvatarInput FromTarget(float2 target, bool dashPressed = false)
            => new(true, target, float2.zero, dashPressed);

        public static AvatarInput FromDirection(float2 direction, bool dashPressed = false)
            => new(false, float2.zero, direction, dashPressed);

        /// <summary>The same input with dash forced off - used where dashing is not allowed but moving
        /// still is.</summary>
        public AvatarInput WithoutDash() => new(HasTarget, Target, Direction, false);

        /// <summary>The same input with dash forced on - a device other than the one steering asked
        /// for it.</summary>
        public AvatarInput WithDash() => new(HasTarget, Target, Direction, true);

        /// <summary>Which way a dash should go, given where the avatar is now. Zero means "the avatar
        /// is already there", and AvatarController falls back to its own facing angle - see Dash.</summary>
        public float2 GetDashDirection(float2 avatarPosition)
        {
            if (!HasTarget) return Direction;

            var toTarget = Target - avatarPosition;
            var distance = math.length(toTarget);
            return distance > math.EPSILON ? toTarget / distance : float2.zero;
        }
    }
}
