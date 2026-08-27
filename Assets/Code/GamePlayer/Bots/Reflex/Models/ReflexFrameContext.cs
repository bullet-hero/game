using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Reflex.Models
{
    // The avatar's own half of the decision. Every speed here is ALREADY scaled by the level's player
    // track (AvatarController.GetSpeedScale), because the bot's reach and the avatar's real step must
    // come out of one formula - a hand-copied moveSpeed * dt diverges the first time PlayerEvents
    // animates Size or Speed, and the failure looks like the bot simply misjudging distances.

    /// <summary>
    /// What the avatar can do this tick, as the bot needs to know it.
    /// </summary>
    public readonly struct ReflexFrameContext
    {
        public readonly float2 AvatarPosition;

        /// <summary> The avatar's collision radius - what every clearance is reduced by, so a "safe"
        /// cell is safe for the whole avatar rather than for its centre. </summary>
        public readonly float AvatarRadius;

        /// <summary> Walking speed, scaled. </summary>
        public readonly float WalkSpeed;

        /// <summary> Dashing speed, scaled by the same factor. </summary>
        public readonly float DashSpeed;

        /// <summary> How long a dash moves for. </summary>
        public readonly float DashTime;

        /// <summary> How long a dash keeps the avatar untouchable. 0 means the feature is off, and the
        /// bot then never dashes to escape - only to reach. </summary>
        public readonly float DashInvulnerability;

        /// <summary> Whether the cooldown would let a dash through right now. </summary>
        public readonly bool CanDash;

        /// <summary> Seconds since the avatar was last hit; enormous before the first one. </summary>
        public readonly float SinceDamage;

        /// <summary> Whether a dash is in flight right now. </summary>
        public readonly bool InDash;

        /// <summary> The unit heading the bot emitted last tick, or zero on the first one. This is
        /// MOMENTUM the decision has to reckon with, not history: during a dash the avatar cannot shed
        /// it, so which way it is already going decides which way it can turn. </summary>
        public readonly float2 Heading;

        public ReflexFrameContext(float2 avatarPosition, float avatarRadius, float walkSpeed,
            float dashSpeed, float dashTime, float dashInvulnerability, bool canDash,
            float sinceDamage = float.MaxValue, bool inDash = false, float2 heading = default)
        {
            SinceDamage = sinceDamage;
            InDash = inDash;
            Heading = heading;
            AvatarPosition = avatarPosition;
            AvatarRadius = avatarRadius;
            WalkSpeed = walkSpeed;
            DashSpeed = dashSpeed;
            DashTime = dashTime;
            DashInvulnerability = dashInvulnerability;
            CanDash = canDash;
        }
    }
}
