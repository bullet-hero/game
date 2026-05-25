using System;
using BH.Core.Models.Instances;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct EffectInstancesGroup : IDisposable
    {
        public NativeHashMap<int, EffectInstance> EffectInstances;
        public NativeArray<int> UserPropertyIds;
        
        public void Dispose()
        {
            EffectInstances.Dispose();
            UserPropertyIds.Dispose();
        }
    }
}