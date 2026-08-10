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
        /// <summary> Seconds travelled into the clip from the track's own starting edge - NOT a clip
        /// position. AudioProvider turns it into one, since the edge is the clip's end when Speeds
        /// is negative and only it knows clip.length. See BuildAudioJob. </summary>
        public NativeArray<float> AudioLocalTimes;

        /// <summary> The track's own signed playback rate (LevelTrack.Speed): its magnitude scales
        /// AudioLocalTimes, its sign picks which end of the clip the track starts from. </summary>
        public NativeArray<float> Speeds;
        public NativeArray<AudioResourceId> AudioResourceIds;
        public NativeArray<float> Volumes;
        public NativeArray<float> StereoPans;
        public NativeArray<FixedBitArray64> AudioMasks;
        public NativeArray<AudioProperties> AudioProperties;
        
        public AudioFrameGroup(int maxTracks)
        {
            AudioLocalTimes = new NativeArray<float>(maxTracks, Allocator.Persistent);
            Speeds = new NativeArray<float>(maxTracks, Allocator.Persistent);
            AudioResourceIds = new NativeArray<AudioResourceId>(maxTracks, Allocator.Persistent);
            Volumes = new NativeArray<float>(maxTracks, Allocator.Persistent);
            StereoPans = new NativeArray<float>(maxTracks, Allocator.Persistent);
            AudioMasks = new NativeArray<FixedBitArray64>(maxTracks, Allocator.Persistent);
            AudioProperties = new NativeArray<AudioProperties>(maxTracks, Allocator.Persistent);
        }
        public void Dispose()
        {
            AudioLocalTimes.Dispose();
            Speeds.Dispose();
            AudioResourceIds.Dispose();
            Volumes.Dispose();
            StereoPans.Dispose();
            AudioMasks.Dispose();
            AudioProperties.Dispose();
        }
    }
}