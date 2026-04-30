using BH.Player.Models.Groups;
using Unity.Collections;
using UnityEngine.Jobs;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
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