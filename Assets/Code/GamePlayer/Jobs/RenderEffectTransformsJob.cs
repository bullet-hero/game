using BH.GamePlayer.Models.Groups;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderEffectTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;

        /// <summary> The provider's own view of which pool slots are switched on. </summary>
        [ReadOnly] public NativeArray<bool> Enabled;

        // The TransformAccessArray index IS the effect index: SetEffectsActive only ever appends at
        // the top and removes from the top downwards, so the active range stays dense and in order -
        // the same assumption EffectIndex2Index below already makes. A hidden slot draws nothing, so
        // moving its transform is wasted work; EffectsProvider hides slots before scheduling this,
        // so a slot coming back is positioned in the very frame it reappears.
        public void Execute(int effectIndex, TransformAccess access)
        {
            if (!Enabled[effectIndex]) return;

            var instanceIndex = IdsFrame.EffectIndex2Index[effectIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[instanceIndex];

            // NoSize, not ApplyTo: the graph draws its own particles and an effect's rect is an anchor
            // and a click target, never the shape of what it emits - see RectTransform2D.ApplyToNoSize.
            // Its own Sizes track is empty for every effect authored so far, and an empty track reads
            // as zero now, so taking it into the scale would collapse the whole system into a point.
            instanceTransform.ApplyToNoSize(access);
        }
    }
}