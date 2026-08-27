namespace BH.GamePlayer.Models
{
    // THE THREE SPEEDS ARE AUTHORED, THE SCALE IS PER FRAME. Keeping the scale separate rather than
    // pre-multiplying it into each speed is what lets a caller hold this struct for a whole replay
    // and only refresh the one field the level's own Player tracks actually move.

    /// <summary> How fast the avatar moves in each of its three modes, and this frame's scaling. </summary>
    public readonly struct AvatarStepSpeeds
    {
        /// <summary> Ordinary walking speed, before <see cref="Scale"/>. </summary>
        public readonly float MoveSpeed;

        /// <summary> Speed for the length of a dash, before <see cref="Scale"/>. </summary>
        public readonly float DashSpeed;

        /// <summary> Speed of the shove a hit gives, before <see cref="Scale"/>. </summary>
        public readonly float KnockoutSpeed;

        /// <summary> This frame's multiplier - the level's Speed track times as much of the player's
        /// size as the avatar's own influence setting lets through. See
        /// <see cref="Utils.AvatarStepMath.GetSpeedScale"/>. </summary>
        public readonly float Scale;

        public AvatarStepSpeeds(float moveSpeed, float dashSpeed, float knockoutSpeed, float scale)
        {
            MoveSpeed = moveSpeed;
            DashSpeed = dashSpeed;
            KnockoutSpeed = knockoutSpeed;
            Scale = scale;
        }

        /// <summary> The same speeds under a different per-frame scaling. </summary>
        public AvatarStepSpeeds Scaled(float scale) => new(MoveSpeed, DashSpeed, KnockoutSpeed, scale);
    }
}
