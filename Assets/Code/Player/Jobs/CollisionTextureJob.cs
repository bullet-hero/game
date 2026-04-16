using Unity.Burst;
using Unity.Jobs;

namespace BH.Player.Jobs
{
    // [BurstCompile(FloatPrecision.Low, FloatMode.Fast, OptimizeFor = OptimizeFor.Performance)]
    public struct CollisionTextureJob : IJobParallelFor
    {
        public void Execute(int index)
        {
            
        }
    }
}