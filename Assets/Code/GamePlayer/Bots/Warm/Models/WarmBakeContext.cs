using BH.SDK.Avatars;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.GamePlayer.Bots.Warm.Models
{
    // EVERYTHING ABOUT THE RUN THAT IS NOT THE LEVEL. It used to carry the avatar's whole tuning as
    // fifteen flattened numbers, because that tuning lived on a ScriptableObject in Services.Shared,
    // three layers above this assembly, and nothing here could reach it. It is AvatarRules now - SDK
    // constants this assembly reads directly - so the flattening had no purpose left and nine of the
    // fifteen are gone.
    //
    // NOTHING ABOUT THE AVATAR ARRIVES HERE ANY MORE - not its speeds, not its windows, not its
    // hitbox, and not the damage timeout, which was the last one to go when GameSettings was deleted.
    // What is left is what this RUN is: its clock, its length, its seed and where the avatar starts.
    //
    // WHAT THE LEVEL'S OWN Player TRACKS DO changes per frame and is read out of each slot (see
    // WarmSlot); folding that in here would make a level that speeds the player up halfway through
    // unplannable.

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

        /// <summary> The avatar's collision radius under a slot's own Player tracks. </summary>
        public float RadiusAt(in WarmSlot slot)
            => slot.PlayerVisible
                ? AvatarRules.AvatarScale * slot.PlayerSize * AvatarRules.CollisionScale
                : 0f;

        /// <summary> Its walking speed under them. </summary>
        public float WalkSpeedAt(in WarmSlot slot)
            => AvatarRules.MoveSpeed * AvatarMovement.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed);

        /// <summary> The speeds one replayed frame is stepped with. </summary>
        public AvatarStepSpeeds SpeedsAt(in WarmSlot slot)
            => AvatarStepSpeeds.Default(
                AvatarMovement.GetSpeedScale(slot.PlayerSize, slot.PlayerSpeed));
    }
}
