using BH.GamePlayer.Models;
using BH.GamePlayer.Utils;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // EVERYTHING ABOUT THE RUN THAT IS NOT THE LEVEL, handed to the bake as plain numbers. The avatar's
    // tuning lives on a ScriptableObject in Services.Shared, three layers above this assembly, so it
    // arrives flattened - the same shape ReflexFrameContext takes for the same reason.
    //
    // THE SPEEDS HERE ARE THE AUTHORED ONES, BEFORE ANY SCALING. What the level's own Player tracks do
    // to them changes per frame and is read out of each slot (see WarmSlot); folding it in here would
    // make a level that speeds the player up halfway through unplannable.

    /// <summary> What one bake is planning for. </summary>
    public readonly struct WarmBakeContext
    {
        /// <summary> Frames per second the level is authored at. </summary>
        public readonly int Framerate;

        /// <summary> How many frames the level holds. </summary>
        public readonly int FrameDuration;

        /// <summary> The resolved seed this run plays under. </summary>
        public readonly uint Seed;

        /// <summary> Where the avatar stands when the level starts. </summary>
        public readonly float2 StartPosition;

        /// <summary> Authored walking speed. </summary>
        public readonly float MoveSpeed;

        /// <summary> Authored dash speed. </summary>
        public readonly float DashSpeed;

        /// <summary> How long a dash lasts, in seconds. </summary>
        public readonly float DashTime;

        /// <summary> How long before another dash may be taken. </summary>
        public readonly float DashCooldown;

        /// <summary> How long a dash keeps the avatar untouchable. 0 switches i-frames off, which is
        /// what a level authored around solid obstacles needs - and the verifier has to honour it
        /// either way or it reports a hit on every deliberate crossing. </summary>
        public readonly float DashInvulnerabilityTime;

        /// <summary> Speed of the shove a hit gives. Only the replay needs it, and only to be honest
        /// about what happens after a hit it already counted. </summary>
        public readonly float KnockoutSpeed;

        /// <summary> How long that shove lasts, with the avatar answering no input - AvatarController's
        /// own damageTime. </summary>
        public readonly float DamageTime;

        /// <summary> How long after a counted hit the game ignores every further collision -
        /// GameSettings.DamageTimeout. Without it a replay counts one overlap once per FRAME where the
        /// game counts it once per second, and the repair pass spends its budget on the difference. </summary>
        public readonly float DamageTimeout;

        /// <summary> The avatar's authored scale, before the level's Size track. </summary>
        public readonly float AvatarScale;

        /// <summary> What fraction of that scale is its collision radius. </summary>
        public readonly float CollisionScale;

        /// <summary> How much of the player's size carries into its speed. </summary>
        public readonly float SizeSpeedInfluence;

        public WarmBakeContext(int framerate, int frameDuration, uint seed,
            float2 startPosition, float moveSpeed, float dashSpeed, float dashTime, float dashCooldown,
            float dashInvulnerabilityTime, float knockoutSpeed, float damageTime, float damageTimeout,
            float avatarScale, float collisionScale, float sizeSpeedInfluence)
        {
            Framerate = framerate;
            FrameDuration = frameDuration;
            Seed = seed;
            StartPosition = startPosition;
            MoveSpeed = moveSpeed;
            DashSpeed = dashSpeed;
            DashTime = dashTime;
            DashCooldown = dashCooldown;
            DashInvulnerabilityTime = dashInvulnerabilityTime;
            KnockoutSpeed = knockoutSpeed;
            DamageTime = damageTime;
            DamageTimeout = damageTimeout;
            AvatarScale = avatarScale;
            CollisionScale = collisionScale;
            SizeSpeedInfluence = sizeSpeedInfluence;
        }

        /// <summary> Seconds one level frame lasts. </summary>
        public float FrameSeconds => Framerate > 0 ? 1f / Framerate : 0f;

        /// <summary> The key a route baked under this context carries. </summary>
        public WarmBakeKey Key => new(Seed, Framerate, FrameDuration);

        /// <summary> The avatar's collision radius under a slot's own Player tracks. </summary>
        public float RadiusAt(in WarmSlot slot)
            => slot.PlayerVisible ? AvatarScale * slot.PlayerSize * CollisionScale : 0f;

        /// <summary> Its walking speed under them. </summary>
        public float WalkSpeedAt(in WarmSlot slot)
            => MoveSpeed * AvatarStepMath.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed,
                SizeSpeedInfluence);

        /// <summary> The speeds one replayed frame is stepped with. </summary>
        public AvatarStepSpeeds SpeedsAt(in WarmSlot slot)
            => new(MoveSpeed, DashSpeed, KnockoutSpeed,
                AvatarStepMath.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed, SizeSpeedInfluence));
    }
}
