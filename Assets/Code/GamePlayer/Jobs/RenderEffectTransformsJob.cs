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
            instanceTransform.ApplyTo(access);
        }
    }
}