using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct AudioFrameGroup : IDisposable
    {
        public NativeArray<float> Timestamps;
        
        public AudioFrameGroup(int maxTracks)
        {
            Timestamps = new NativeArray<float>(maxTracks, Allocator.Persistent);
        }
        public void Dispose()
        {
            Timestamps.Dispose();
        }
    }
}