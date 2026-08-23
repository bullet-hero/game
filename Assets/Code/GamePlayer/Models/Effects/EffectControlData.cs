using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;

namespace BH.GamePlayer.Models.Effects
{
    // RandomSeed rides along here rather than being derived inside EffectsProvider because a VFX
    // graph is seeded once, at Reinit, from the pool slot - and the pool slot knows an effect index,
    // not the object's layer or start frame. BuildInstancesJob has both in hand already, so the seed
    // is computed where the inputs are and carried the rest of the way as plain data.

    public struct EffectControlData
    {
        public float LocalTime;
        public float StopLocalTime;
        public bool HasStopLocalTime;

        // Rides along for the same reason RandomSeed does: the pool slot knows an effect index, and
        // an effect's curves are keyed by EffectId in LevelState's CurvesGroup. BuildInstancesJob has the
        // id in hand already, so it travels as plain data rather than being looked up twice.

        /// <summary> Which effect resource this slot is playing - the key EffectsProvider reads its
        /// curves and gradient by. </summary>
        public EffectId EffectId;

        /// <summary> Seed handed to VisualEffect.startSeed, so a graph's own particle randomness
        /// replays with the level. Constant for one effect object across the whole level. </summary>
        public uint RandomSeed;

        /// <summary> Which EffectState this frame's properties were built from - see Core's
        /// EffectInstancesGroup.StateVersions. EffectsProvider re-pushes the properties and replays
        /// the effect whenever this changes, which is what makes an edit visible without scrubbing.
        /// </summary>
        public uint StateVersion;

        // These two are the graph's own spawn shape, and EffectTimeData needs them to know how far
        // back a replay actually has to reach (see its ReplayStart). They ride along instead of being
        // read off EffectProperties in the job, because that struct is ~800 bytes and the simulate job
        // has no reason to touch it. Both come straight from the properties built for the same frame -
        // Loop gates BOTH spawners in the graph (constant rate when set, a single burst when not), so
        // the pair is the whole answer to "can anything spawned before this window still be alive".

        /// <summary> Longest lifetime a particle of this effect can be given. Zero means unknown -
        /// the replay then covers the whole history, as it always did. </summary>
        public float LifetimeMax;

        /// <summary> Whether the graph spawns continuously (constant rate) rather than once. </summary>
        public bool Loop;

        public EffectControlData(float localTime, EffectConfigState configState, in RandomSource src,
            uint stateVersion, EffectId effectId, float lifetimeMax, bool loop)
        {
            LocalTime = localTime;
            HasStopLocalTime = configState.hasStopLocalTime;
            StopLocalTime = configState.stopLocalTime;
            StateVersion = stateVersion;
            EffectId = effectId;
            LifetimeMax = lifetimeMax;
            Loop = loop;

            // Frame-independent on purpose: a graph reseeded every frame would restart its own
            // random streams mid-flight. The effect object's identity is the whole key.
            RandomSeed = src.Key(RandomTracks.Effect_Graph, 0).NextUInt(0);
        }
    }
}
