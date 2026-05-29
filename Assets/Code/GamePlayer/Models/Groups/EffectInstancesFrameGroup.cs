using System;
using BH.GamePlayer.Models.Effects;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct EffectInstancesFrameGroup : IDisposable
    {
        // access by effectIndex (objectId => instanceIndex => effectInstanceIndex)

        public NativeArray<EffectFrameData> EffectData;
        public NativeArray<EffectProperties> EffectProperties;
        
        public EffectInstancesFrameGroup(int maxInstances)
        {
            EffectData = new NativeArray<EffectFrameData>(maxInstances, Allocator.Persistent);
            EffectProperties = new NativeArray<EffectProperties>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectData.Dispose();
            EffectProperties.Dispose();
        }
    }
}