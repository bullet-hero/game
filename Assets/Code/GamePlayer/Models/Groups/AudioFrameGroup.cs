using System;
using BH.GamePlayer.Models.Audio;
using BH.SDK.Models.Primitives.Resources;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct AudioFrameGroup : IDisposable
    {
        public NativeArray<float> AudioLocalTimes;
        public NativeArray<AudioResourceId> AudioResourceIds;
        public NativeArray<float> Volumes;
        public NativeArray<float> StereoPans;
        public NativeArray<FixedBitArray64> AudioMasks;
        public NativeArray<AudioProperties> AudioProperties;
        
        public AudioFrameGroup(int maxTracks)
        {
            AudioLocalTimes = new NativeArray<float>(maxTracks, Allocator.Persistent);
            AudioResourceIds = new NativeArray<AudioResourceId>(maxTracks, Allocator.Persistent);
            Volumes = new NativeArray<float>(maxTracks, Allocator.Persistent);
            StereoPans = new NativeArray<float>(maxTracks, Allocator.Persistent);
            AudioMasks = new NativeArray<FixedBitArray64>(maxTracks, Allocator.Persistent);
            AudioProperties = new NativeArray<AudioProperties>(maxTracks, Allocator.Persistent);
        }
        public void Dispose()
        {
            AudioLocalTimes.Dispose();
            AudioResourceIds.Dispose();
            Volumes.Dispose();
            StereoPans.Dispose();
            AudioMasks.Dispose();
            AudioProperties.Dispose();
        }
    }
}