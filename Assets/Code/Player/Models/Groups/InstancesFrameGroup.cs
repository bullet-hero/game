using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct InstancesFrameGroup : IDisposable
    {
        /// <summary>Converter from frameIndex to parentFrameIndex, build in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        
        public NativeArray<bool> VisibleMask;
        
        // 2 array, 2 jobs, parenting requires precalculation in 1 job
        public NativeArray<InstanceTransform> LocalTransforms;
        public NativeArray<InstanceTransform> GlobalTransforms;
        
        #if DEBUG
        public NativeArray<FixedString64Bytes> DebugNames;
        #endif

        public InstancesFrameGroup(int maxInstances)
        {
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            VisibleMask = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            LocalTransforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
            GlobalTransforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
            
            #if DEBUG
            DebugNames = new NativeArray<FixedString64Bytes>(maxInstances, Allocator.Persistent);
            #endif
        }
        public void Dispose()
        {
            ParentFrameIndexes.Dispose();
            VisibleMask.Dispose();
            LocalTransforms.Dispose();
            GlobalTransforms.Dispose();
            
            #if DEBUG
            DebugNames.Dispose();
            #endif
        }
    }
}