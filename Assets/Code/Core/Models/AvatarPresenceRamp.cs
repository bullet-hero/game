using BH.Core.Utils;
using BH.SDK.Models.Enums;
using BH.SDK.Rules;
using Unity.Mathematics;

namespace BH.Core.Models
{
    // THE AVATAR APPEARING AND GOING AWAY, AS A VALUE - the same shape CheckpointRamp takes, and for
    // the same reason: the arithmetic of a feature belongs somewhere an EditMode test can reach it,
    // while the service above only wires. What is left up there is one multiply into a scale.
    //
    // IT IS A PRESENCE, NOT A SCALE, and the distinction is what keeps it composable. The avatar's
    // drawn size is already the product of AvatarRules.AvatarScale and the level's own Player Size
    // track (AvatarController writes `frameData.Visible ? AvatarScale * frameData.Size : 0f`), so
    // this multiplies into that rather than replacing it - a level that shrinks the player still
    // shrinks it while the spawn plays.
    //
    // TIME IS REAL SECONDS, like CheckpointRamp's, and the caller gets them for free: PlayData's
    // inframe clock accumulates raw Time.deltaTime with no speedModifier on it, so a run at half
    // speed still spawns in AvatarRules.SpawnTime - and a paused one freezes the animation mid-way,
    // which is correct rather than incidental (see docs/issues/MOVEMENT_HISTORY.md 12 for what a
    // clock that stops without saying so costs).
    //
    // THE TWO EASES ARE NOT SYMMETRIC AND SAY DIFFERENT THINGS. A spawn is OutBack - it overshoots
    // its size by about a tenth and settles, which reads as being PUT there. A despawn is a decay:
    // presence drops fast and the last of it lingers, so the body compresses to a point and the
    // point holds for a beat rather than blinking out. Reversing either makes a birth read as a
    // deflation and a death as a snap.
    //
    // THE SPAWN OVERSHOOT REACHES THE HITBOX, and it is safe by a margin rather than by a clamp:
    // CollisionScale is 0.4 of the drawn body, OutBack peaks near 1.1, and 0.4 x 1.1 = 0.44 is
    // still inside the 0.5 the silhouette occupies. So even at the peak of the pop the hitbox is
    // smaller than what is drawn, which is the promise AvatarRules makes about it in the first
    // place. AvatarPresenceRampTests pins that product rather than leaving it to two constants in
    // different assemblies.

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

        // THE FINISHED FLAG IS REPORTED ON THE STEP THAT LANDS, exactly once, and the phase has
        // already moved on by the time the caller sees it - the same contract CheckpointRamp.Step
        // keeps about its respawn. A caller that removes the avatar on a finished despawn therefore
        // removes it once rather than every frame afterwards.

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
