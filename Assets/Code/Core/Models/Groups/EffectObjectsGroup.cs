using System;
using Core.Models.Objects;
using Unity.Collections;

namespace Core.Models.Groups
{
    public struct EffectObjectsGroup : IDisposable
    {
        public NativeHashMap<int, EffectInstance> EffectInstances;
        
        public void Dispose()
        {
            EffectInstances.Dispose();
        }
    }
}