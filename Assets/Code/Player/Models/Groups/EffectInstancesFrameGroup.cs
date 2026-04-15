using System;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct EffectInstancesFrameGroup : IDisposable
    {
        // access by effectIndex (objectId => instanceIndex => effectInstanceIndex)

        public NativeArray<UniversalVFXData> EffectsData;
        public NativeArray<FixedBitArray64> EffectMasks;
        
        public EffectInstancesFrameGroup(int maxInstances)
        {
            EffectsData = new NativeArray<UniversalVFXData>(maxInstances, Allocator.Persistent);
            EffectMasks = new NativeArray<FixedBitArray64>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectsData.Dispose();
            EffectMasks.Dispose();
        }
    }
}