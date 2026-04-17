using BH.Player.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct RenderEffectTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        
        public void Execute(int effectIndex, TransformAccess access)
        {
            var index = IdsFrame.EffectIndex2Index[effectIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
            instanceTransform.ApplyTo(access);
        }
    }
}