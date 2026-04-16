using System;
using Unity.Collections;

namespace BH.Player.Models.Groups
{
    public struct EffectInstancesFrameGroup : IDisposable
    {
        // access by effectIndex (objectId => instanceIndex => effectInstanceIndex)

        public NativeArray<EffectFrameData> EffectData;
        public NativeArray<UniversalVFXProperties> EffectProperties;
        
        public EffectInstancesFrameGroup(int maxInstances)
        {
            EffectData = new NativeArray<EffectFrameData>(maxInstances, Allocator.Persistent);
            EffectProperties = new NativeArray<UniversalVFXProperties>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectData.Dispose();
            EffectProperties.Dispose();
        }
    }
}