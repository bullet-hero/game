using System;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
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

        public AudioGroup(int audioCount, int keyframesCapacity)
        {
            Instances = new NativeHashMap<int, AudioInstance>(audioCount, Allocator.Persistent);
            EffectInstances = new NativeHashMap<int, AudioEffectsInstance>(audioCount, Allocator.Persistent);
            VolumeStates = new NativeListedHashMap<int, FloatKeyState>(audioCount, keyframesCapacity, Allocator.Persistent);
            StereoPanStates = new NativeListedHashMap<int, FloatKeyState>(audioCount, keyframesCapacity, Allocator.Persistent);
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