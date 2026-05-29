using BH.Player.Models.Groups;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct RenderEffectTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        
        public void Execute(int effectIndex, TransformAccess access)
        {
            var instanceIndex = IdsFrame.EffectIndex2Index[effectIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[instanceIndex];
            instanceTransform.ApplyTo(access);
        }
    }
}