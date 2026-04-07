using Unity.Burst;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.Player.Jobs
{
    [BurstCompile]
    public struct RenderTextureInstancesJob : IJobParallelFor
    {
        [ReadOnly] public NativeArray<float3> Pos;
        [ReadOnly] public NativeArray<float> Rot;
        [ReadOnly] public NativeArray<float2> Sca;
        
        public void Execute(int index)
        {
            
        }
    }
}