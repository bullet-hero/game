using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Core.Models
{
    // A PRESENCE, not a scale: it multiplies into AvatarScale * the Player Size track. Time is REAL seconds.
    // Spawn is OutBack (peak ~1.1; the hitbox stays inside the silhouette, pinned by a test).
    // AVATAR_MOVEMENT.md

    /// <summary> The avatar's spawn and despawn as a pure state machine over real seconds. </summary>
    public struct AvatarPresenceRamp
    {
        /// <summary> Which way the avatar is going, if either. </summary>
        public enum Phase : byte
        {
            /// <summary> No animation; the avatar is simply present or simply gone. </summary>
            None = 0,

            /// <summary> Growing into the level. </summary>
            Spawning = 1,

            /// <summary> Compressing to a point. </summary>
            Despawning = 2,
        }

        /// <summary> Grows the avatar past its size and settles back - it is PUT there. </summary>
        public const EaseType SpawnEase = EaseType.OutBack;

        /// <summary> Drops fast and lingers - the body compresses to a point that holds a beat. </summary>
        public const EaseType DespawnEase = EaseType.OutQuad;

        /// <summary> Which half is running, if either. </summary>
        public Phase Current { get; private set; }

        /// <summary> Real seconds spent in the current half. </summary>
        public float Elapsed { get; private set; }

        /// <summary> Whether either half is running. </summary>
        public readonly bool IsRunning => Current != Phase.None;

        // RE-ENTERING IS LEGAL AND RESTARTS THE HALF. A death during a spawn, or a respawn during a
        // despawn, is an ordinary thing for a run that is being rewound - and unlike CheckpointRamp
        // there is no base value to protect, since both ends of this one are literally 0 and 1.

        /// <summary> Starts the avatar growing in from nothing. </summary>
        public void BeginSpawn()
        {
            Current = Phase.Spawning;
            Elapsed = 0f;
        }

        /// <summary> Starts the avatar compressing to a point. </summary>
        public void BeginDespawn()
        {
            Current = Phase.Despawning;
            Elapsed = 0f;
        }

        // Finished is reported on the step that lands, exactly once, with the phase already moved on (as in
        // CheckpointRamp.Step): a caller removing the avatar on a finished despawn does it once.

        /// <summary> Advances by <paramref name="deltaSeconds"/> of REAL time. <paramref name="presence"/>
        /// is what the avatar's scale should now be multiplied by - it exceeds 1 briefly during a
        /// spawn - and <paramref name="finished"/> is true on the one step that completes a half.
        /// False when nothing is running, and then nothing is written. </summary>
        public bool Step(float deltaSeconds, out float presence, out bool finished)
        {
            presence = 0f;
            finished = false;

            if (!IsRunning) return false;

            Elapsed += deltaSeconds;
            var t = AvatarRules.SpawnTime > 0f
                ? math.saturate(Elapsed / AvatarRules.SpawnTime)
                : 1f;

            var spawning = Current == Phase.Spawning;
            presence = Resolve(Current, t);

            if (t < 1f) return true;

            // Written exactly rather than left at the ease's own answer: an avatar has to end up at
            // its real size or at nothing, not within a float of either.
            presence = spawning ? 1f : 0f;
            finished = true;
            Current = Phase.None;
            Elapsed = 0f;
            return true;
        }

        /// <summary> Abandons a half and hands back the value to settle on - the end it was heading
        /// for. False when none was running, and then nothing is written. </summary>
        public bool Cancel(out float presence)
        {
            presence = 0f;
            if (!IsRunning) return false;

            presence = Current == Phase.Spawning ? 1f : 0f;
            Current = Phase.None;
            Elapsed = 0f;
            return true;
        }

        /// <summary> What a half of the ramp is worth at <paramref name="t"/> in [0, 1]. Public
        /// because it is the whole of the curve, and a test asserting the shape should not have to
        /// step a clock to see it. </summary>
        public static float Resolve(Phase phase, float t)
        {
            switch (phase)
            {
                case Phase.Spawning: return Easings.Get(math.saturate(t), SpawnEase);
                case Phase.Despawning: return 1f - Easings.Get(math.saturate(t), DespawnEase);
                default: return 1f;
            }
        }
    }
}
