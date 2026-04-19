using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct AudioFrameGroup : IDisposable
    {
        public NativeArray<float> LocalTimes;
        public NativeArray<int> ResourceIds;
        
        public AudioFrameGroup(int maxTracks)
        {
            LocalTimes = new NativeArray<float>(maxTracks, Allocator.Persistent);
            ResourceIds = new NativeArray<int>(maxTracks, Allocator.Persistent);
        }
        public void Dispose()
        {
            LocalTimes.Dispose();
            ResourceIds.Dispose();
        }
    }
}