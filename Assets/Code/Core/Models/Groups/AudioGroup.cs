using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Utils;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<AudioId, AudioInstance> Instances;
        public NativeHashMap<AudioId, AudioEffectsInstance> EffectInstances; // if no effect, therefore useMixer = false
        public NativeListedHashMap<AudioId, FloatKeyState> VolumeStates;
        public NativeListedHashMap<AudioId, FloatKeyState> StereoPanStates;

        public void Add(LevelTrack track, int framerate)
        {
            var trackInstance = new AudioInstance(track, framerate);
            var volume = track.Effects.Volumes.Select(flt => new FloatKeyState(flt, framerate));
            var stereoPan = track.Effects.StereoPans.Select(flt => new FloatKeyState(flt, framerate));
            
            Instances.Add(track.AudioId, trackInstance);
            VolumeStates.AddRange(track.AudioId, volume, track.Effects.Volumes.Count);
            StereoPanStates.AddRange(track.AudioId, stereoPan, track.Effects.StereoPans.Count);
            if (track.Effects.Active)
                EffectInstances.Add(track.AudioId, new AudioEffectsInstance(track.Effects));
        }
        public void Remove(AudioId audioId)
        {
            Instances.Remove(audioId);
            VolumeStates.Remove(audioId);
            StereoPanStates.Remove(audioId);
            EffectInstances.Remove(audioId);
        }
        public void Clear()
        {
            Instances.Clear();
            VolumeStates.Clear();
            StereoPanStates.Clear();
            EffectInstances.Clear();
        }
        
        public void SetFrameRange(AudioId audioId, int startFrame, int endFrame, int framerate)
        {
            var instance = Instances[audioId];
            instance.StartFrame = startFrame;
            instance.EndFrame = endFrame;
            instance.StartTime = FrameUtils.ToTime(startFrame, framerate);
            instance.EndTime = FrameUtils.ToTime(endFrame, framerate);
            Instances[audioId] = instance;
        }
        
        public AudioGroup(int audioCapacity, int keyframesCapacity)
        {
            Instances = new NativeHashMap<AudioId, AudioInstance>(audioCapacity, Allocator.Persistent);
            EffectInstances = new NativeHashMap<AudioId, AudioEffectsInstance>(audioCapacity, Allocator.Persistent);
            VolumeStates = new NativeListedHashMap<AudioId, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
            StereoPanStates = new NativeListedHashMap<AudioId, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
        }
        public void Dispose()
        {
            Instances.Dispose();
            EffectInstances.Dispose();
            VolumeStates.Dispose();
            StereoPanStates.Dispose();
        }
    }
}