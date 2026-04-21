using System;
using BH.Shared.Collections;
using Core.Models.Instances;
using Core.Models.Keyframes;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<int, AudioInstance> Instances;
        public NativeHashMap<int, AudioEffectsInstance> EffectInstances; // if no effect, therefore useMixer = false
        public NativeListedHashMap<int, FloatKeyState> VolumeStates;
        public NativeListedHashMap<int, FloatKeyState> StereoPanStates;
        
        public void Dispose()
        {
            Instances.Dispose();
            EffectInstances.Dispose();
            VolumeStates.Dispose();
            StereoPanStates.Dispose();
        }
    }
}