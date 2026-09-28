using Unity.Mathematics;

namespace BH.Services.Shared.Avatars
{
    // What one frame of control resolves to, whatever produced it. Two shapes, not three: either there
    // is a cursor to chase (every Absolute and Relative mode, on every device) or there is a bare
    // direction (every Direction mode). The avatar itself never learns which device is driving it, and
    // that is what keeps four devices x three modes from reaching AvatarController as twelve cases.
    //
    // The chase is deliberate and not a snap: the avatar drives towards Target at its own moveSpeed and
    // lags behind a fast mouse, so a cursor mode is a different way to steer rather than teleporting.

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
