using BH.Core.Models;
using BH.Core.Models.States;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;

namespace BH.GamePlayer.Models.Effects
{
    // RandomSeed is computed in BuildInstancesJob, which has the layer and start frame; the pool slot knows
    // only an effect index. It is carried here as plain data because the VFX graph is seeded once, at Reinit.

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

        // The graph's own spawn shape, read by EffectTimeData.ReplayStart; carried here because the simulate
        // job has no reason to touch EffectProperties (~800 bytes). Loop gates BOTH spawners, so the pair
        // says whether anything spawned before the replay window can still be alive.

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
