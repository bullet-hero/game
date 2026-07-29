using System;
using BH.GamePlayer.Models.Effects;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct EffectInstancesFrameGroup : IDisposable
    {
        // access by effectIndex (objectId => instanceIndex => effectInstanceIndex)

        public NativeArray<EffectControlData> EffectData;
        public NativeArray<FixedBitArray64> EffectUpdateMasks;
        public NativeArray<EffectProperties> EffectProperties;
        
        public EffectInstancesFrameGroup(int maxInstances)
        {
            EffectData = new NativeArray<EffectControlData>(maxInstances, Allocator.Persistent);
            EffectUpdateMasks = new NativeArray<FixedBitArray64>(maxInstances, Allocator.Persistent);
            EffectProperties = new NativeArray<EffectProperties>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectData.Dispose();
            EffectUpdateMasks.Dispose();
            EffectProperties.Dispose();
        }
    }
}