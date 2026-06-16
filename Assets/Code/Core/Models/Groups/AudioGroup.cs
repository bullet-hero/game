using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.SDK.Models.Audio;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<int, AudioInstance> Instances;
        public NativeHashMap<int, AudioEffectsInstance> EffectInstances; // if no effect, therefore useMixer = false
        public NativeListedHashMap<int, FloatKeyState> VolumeStates;
        public NativeListedHashMap<int, FloatKeyState> StereoPanStates;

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
        public void Remove(int audioId)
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
        
        public AudioGroup(int audioCapacity, int keyframesCapacity)
        {
            Instances = new NativeHashMap<int, AudioInstance>(audioCapacity, Allocator.Persistent);
            EffectInstances = new NativeHashMap<int, AudioEffectsInstance>(audioCapacity, Allocator.Persistent);
            VolumeStates = new NativeListedHashMap<int, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
            StereoPanStates = new NativeListedHashMap<int, FloatKeyState>(audioCapacity, keyframesCapacity, Allocator.Persistent);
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