using BH.SDK.Avatars;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // Everything about the run that is not the level: clock, length, seed, avatar start. Avatar tuning
    // is AvatarRules (SDK constants) and the level's Player tracks change per frame, so they are read
    // out of each WarmSlot; folding them in here would make a level that speeds the player up unplannable.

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












        public WarmBakeContext(int framerate, int frameDuration, uint seed, float2 startPosition)
        {
            Framerate = framerate;
            FrameDuration = frameDuration;
            Seed = seed;
            StartPosition = startPosition;
        }

        /// <summary> Seconds one level frame lasts. </summary>
        public float FrameSeconds => Framerate > 0 ? 1f / Framerate : 0f;

        /// <summary> The key a route baked under this context carries. </summary>
        public WarmBakeKey Key => new(Seed, Framerate, FrameDuration);

        /// <summary> The avatar's collision radius under a slot's own Player tracks. Visibility does not
        /// enter: a hidden avatar is hit all the same (AvatarController.CollisionRadius). </summary>
        public float RadiusAt(in WarmSlot slot)
            => AvatarRules.AvatarScale * slot.PlayerSize * AvatarRules.CollisionScale;

        /// <summary> Its walking speed under them. </summary>
        public float WalkSpeedAt(in WarmSlot slot)
            => AvatarRules.MoveSpeed * AvatarMovement.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed);

        /// <summary> The speeds one replayed frame is stepped with. </summary>
        public AvatarStepSpeeds SpeedsAt(in WarmSlot slot)
            => AvatarStepSpeeds.Default(
                AvatarMovement.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed));
    }
}
