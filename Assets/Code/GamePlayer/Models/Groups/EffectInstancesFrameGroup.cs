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

        // EffectProperties is ~800 bytes and NativeArray's indexer returns it BY VALUE, so reading
        // one bool out of it per slot per frame copied the whole struct - 160 KB a frame at 200
        // effects, for 200 bits. Render is the only field a provider needs before it knows whether
        // the slot is worth touching at all, so it is mirrored here as its own array.

        /// <summary> Mirror of EffectProperties.Core_Render - whether the slot draws at all this
        /// frame. See EffectsProvider.SyncRender. </summary>
        public NativeArray<bool> EffectRenders;

        public EffectInstancesFrameGroup(int maxInstances)
        {
            EffectData = new NativeArray<EffectControlData>(maxInstances, Allocator.Persistent);
            EffectUpdateMasks = new NativeArray<FixedBitArray64>(maxInstances, Allocator.Persistent);
            EffectProperties = new NativeArray<EffectProperties>(maxInstances, Allocator.Persistent);
            EffectRenders = new NativeArray<bool>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            EffectData.Dispose();
            EffectUpdateMasks.Dispose();
            EffectProperties.Dispose();
            EffectRenders.Dispose();
        }
    }
}