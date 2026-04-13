using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct IdsFrameGroup : IDisposable
    {
        [ReadOnly] public NativeReference<int> FrameCount;
        
        /// <summary>Ids in current frame, build before everything</summary>
        public NativeArray<int> Ids;
        
        /// <summary>Converter from objectId to frameIndex for frame, build before everything</summary>
        public NativeHashMap<int, int> Id2FrameIndex;
        
        public bool HasIds => FrameCount.Value > 0;
        
        public IdsFrameGroup(int maxInstances)
        {
            FrameCount = new NativeReference<int>(0, Allocator.Persistent);
            Ids = new NativeArray<int>(maxInstances, Allocator.Persistent);
            Id2FrameIndex = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameCount.Dispose();
            Ids.Dispose();
            Id2FrameIndex.Dispose();
        }
    }
}