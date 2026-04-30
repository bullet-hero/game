using BH.Player.Models.Groups;
using Unity.Jobs;

namespace BH.Player.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesParentingJob : IJobParallelFor
    {
        public InstancesFrameGroup FrameInstances;
        
        public void Execute(int index)
        {
            var currentIndex = index;
            var transform = FrameInstances.LocalTransforms[currentIndex];
            
            while (TryGetParentIndex(currentIndex, out var parentIndex))
            {
                currentIndex = parentIndex;
                var parentTransform = FrameInstances.LocalTransforms[currentIndex];
                transform.Apply(parentTransform);
            }
            
            FrameInstances.GlobalTransforms[index] = transform;
        }

        private bool TryGetParentIndex(int index, out int parentIndex)
        {
            parentIndex = FrameInstances.ParentFrameIndexes[index];
            
            // at this moment instances can have parent only instance, therefore it's only user-defined.
            // user-defined is 0, 1, 2, 3, 4... , game-defined is ...-4, -3, -2, -1
            return parentIndex >= 0;
        }
    }
}