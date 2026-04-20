using System;
using BH.Shared.Collections;
using Core.Models.Keyframes;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct AudioGroup : IDisposable
    {
        public NativeHashMap<int, AudioInstance> Instances;
        public NativeHashMap<int, AudioEffectsInstance> EffectInstances; // if no effect, therefore useMixer = false
        public NativeListedHashMap<int, FltState> VolumeStates;
        public NativeListedHashMap<int, FltState> StereoPanStates;
        
        public void Dispose()
        {
            Instances.Dispose();
            EffectInstances.Dispose();
            VolumeStates.Dispose();
            StereoPanStates.Dispose();
        }
    }
}