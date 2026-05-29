using System;
using BH.Shared.Transforms;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct InstancesFrameGroup : IDisposable
    {
        /// <summary>Converter from frameIndex to parentFrameIndex, build in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        
        public NativeArray<bool> VisibleMask;
        
        // 2 array, 2 jobs, parenting requires precalculation in 1 job
        public NativeArray<RectTransform2D> LocalTransforms;
        public NativeArray<RectTransform2D> GlobalTransforms;

        public InstancesFrameGroup(int maxInstances)
        {
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            VisibleMask = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            LocalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
            GlobalTransforms = new NativeArray<RectTransform2D>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            ParentFrameIndexes.Dispose();
            VisibleMask.Dispose();
            LocalTransforms.Dispose();
            GlobalTransforms.Dispose();
        }
    }
}