using System;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Rules;
using Unity.Collections;
using Unity.Jobs;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesParentingJob : IJobParallelFor
    {
        [ReadOnly] public IdsFrameGroup FrameIds;
        [ReadOnly] public int MaxChildInherit;
        
        [NativeDisableParallelForRestriction] public InstancesFrameGroup FrameInstances;
        [NativeDisableParallelForRestriction] public TextureInstancesFrameGroup FrameTextureInstances;
        
        public void Execute(int index)
        {
            var id = FrameIds.Ids[index];
            var instanceIndex = FrameIds.Id2InstanceIndex[id];
            var textureInstanceIndex = FrameIds.Index2TextureIndex[instanceIndex];
            
            Span<int> childIndexStack = stackalloc int[MaxChildInherit];
            var stackCounter = 0;

            var currentIndex = instanceIndex;
            while (true)
            {
                var parentIndex = FrameIds.ParentFrameIndexes[currentIndex];
                if (parentIndex < IdRules.MinInstanceIndex) break;
                
                childIndexStack[stackCounter++] = currentIndex;
                currentIndex = parentIndex;
                
                if (stackCounter > MaxChildInherit)
                    throw new IndexOutOfRangeException(
                        $"Too deep inheritance for child, frameIndex:{index}, max is {MaxChildInherit}");
            }

            var transform = FrameInstances.LocalTransforms[currentIndex];
            var visible = FrameInstances.LocalVisibleMasks[currentIndex];
            while (stackCounter > 0)
            {
                var childIndex = childIndexStack[--stackCounter];
                
                var parentTransform = transform;
                transform = FrameInstances.LocalTransforms[childIndex];
                transform.Apply(parentTransform);
                
                var childVisible = FrameInstances.LocalVisibleMasks[childIndex];
                visible = visible && childVisible;
            }
            
            FrameInstances.GlobalTransforms[instanceIndex] = transform;
            FrameInstances.GlobalVisibleMasks[instanceIndex] = visible;
            
            FrameTextureInstances.TextureMatrices[textureInstanceIndex] = transform.GetRootMatrix();
            FrameTextureInstances.TextureVisibles[textureInstanceIndex] = visible;
        }
    }
}