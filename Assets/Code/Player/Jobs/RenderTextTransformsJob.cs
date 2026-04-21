using BH.Player.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct RenderTextTransformsJob : IJobParallelForTransform
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        
        public void Execute(int textIndex, TransformAccess access)
        {
            var index = IdsFrame.TextIndex2Index[textIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
            instanceTransform.ApplyTo(access);
        }
    }
}