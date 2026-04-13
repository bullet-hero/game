using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct InstancesFrameGroup : IDisposable
    {
        /// <summary>Converter from frameIndex to parentFrameIndex, build in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        public NativeArray<bool> VisibleMask;
        public NativeArray<InstanceTransform> Transforms;
        
        #if DEBUG
        public NativeArray<FixedString64Bytes> DebugNames;
        #endif

        public InstancesFrameGroup(int maxInstances)
        {
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            VisibleMask = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            Transforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
            
            #if DEBUG
            DebugNames = new NativeArray<FixedString64Bytes>(maxInstances, Allocator.Persistent);
            #endif
        }
        public void Dispose()
        {
            ParentFrameIndexes.Dispose();
            VisibleMask.Dispose();
            Transforms.Dispose();
            
            #if DEBUG
            DebugNames.Dispose();
            #endif
        }
    }
}