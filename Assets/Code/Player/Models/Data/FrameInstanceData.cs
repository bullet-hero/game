using System;
using Unity.Collections;

namespace BH.Player.Models.Data
{
    public struct FrameInstanceData : IDisposable
    {
        /// <summary>Converter from frameIndex to parentFrameIndex, build in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        public NativeArray<bool> VisibleMask;
        public NativeArray<InstanceTransform> Transforms;

        public FrameInstanceData(int maxInstances)
        {
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            VisibleMask = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            Transforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            ParentFrameIndexes.Dispose();
            VisibleMask.Dispose();
            Transforms.Dispose();
        }
    }
}