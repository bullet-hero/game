using System;
using BH.Core.Models.Primitives;
using BH.GamePlayer.Models.Groups;
using BH.SDK.Models.Enum;
using BH.SDK.Rules;
using BH.Shared.Transforms;
using Unity.Assertions;
using Unity.Collections;
using Unity.Jobs;
using Unity.Mathematics;

namespace BH.GamePlayer.Jobs
{
#if BH_USE_BURST
    [Unity.Burst.BurstCompile(Unity.Burst.FloatPrecision.Low, Unity.Burst.FloatMode.Fast, OptimizeFor = Unity.Burst.OptimizeFor.Performance)]
#endif
    public struct BuildInstancesParentingJob : IJobParallelFor
    {
        [ReadOnly] public int MaxChildInherit;
        
        [ReadOnly] public IdsFrameGroup FrameIds;
        
        public NativeArray<ObjectType> FrameObjectTypes;
        [ReadOnly] public NativeArray<bool> LocalVisibleMasks;
        [ReadOnly] public NativeArray<RectTransform2D> LocalTransforms;
        
        public NativeArray<bool> GlobalVisibleMasks;
        public NativeArray<RectTransform2D> GlobalTransforms;
        
        [NativeDisableParallelForRestriction]
        public NativeArray<bool> TextureVisibles;
        [NativeDisableParallelForRestriction]
        public NativeArray<float4x4> TextureMatrices;
        
        public void Execute(int index)
        {
            Span<int> childIndexStack = stackalloc int[MaxChildInherit];
            var stackCounter = 0;

            var currentIndex = index;
            while (true)
            {
                var parentIndex = FrameIds.ParentFrameIndexes[currentIndex];
                if (parentIndex == FrameIndex.Invalid) break;

                Assert.IsTrue(stackCounter < MaxChildInherit,
                    $"Too deep inheritance for child, frameIndex:{index}, max is {MaxChildInherit}");
                
                childIndexStack[stackCounter++] = currentIndex;
                currentIndex = parentIndex;
            }

            var transform = LocalTransforms[currentIndex];
            var visible = LocalVisibleMasks[currentIndex];
            while (stackCounter > 0)
            {
                var childIndex = childIndexStack[--stackCounter];
                
                var parentTransform = transform;
                transform = LocalTransforms[childIndex];
                transform.Apply(parentTransform);
                
                var childVisible = LocalVisibleMasks[childIndex];
                visible = visible && childVisible;
            }
            
            GlobalTransforms[index] = transform;
            GlobalVisibleMasks[index] = visible;

            // special optimization for texture processing (phones are struggling)
            if (FrameObjectTypes[index] == ObjectType.TextureObject)
            {
                // Invalid means the texture index space was full this frame and this object was
                // dropped from it (see BuildIdsJob).
                var textureInstanceIndex = FrameIds.Index2TextureIndex[index];
                if (textureInstanceIndex != FrameIndex.Invalid)
                {
                    TextureMatrices[textureInstanceIndex] = transform.GetRootMatrix();
                    TextureVisibles[textureInstanceIndex] = visible;
                }
            }
        }
    }
}