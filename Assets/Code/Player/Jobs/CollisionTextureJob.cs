using BH.Player.Models.Groups;
using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct CollisionTextureJob : IJobParallelFor
    {
        [ReadOnly] public IdsFrameGroup IdsFrame;
        [ReadOnly] public InstancesFrameGroup InstancesFrame;
        [ReadOnly] public TextureInstancesFrameGroup TextureInstancesFrame;
        
        public void Execute(int textureIndex)
        {
            var index = IdsFrame.TextureIndex2Index[textureIndex];
            var instanceTransform = InstancesFrame.GlobalTransforms[index];
        }
    }
}