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

        // Render is mirrored as its own array: EffectProperties is ~800 bytes and the indexer returns it by
        // value, so reading one bool per slot per frame copied the whole struct (160 KB at 200 effects).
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