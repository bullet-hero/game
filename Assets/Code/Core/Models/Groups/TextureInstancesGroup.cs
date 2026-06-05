using System;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Registries;
using BH.Shared.Collections;
using Unity.Collections;

namespace BH.Core.Models.Groups
{
    public struct TextureInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstance> TextureInstances;
        public NativeListedHashMap<int, ColorKeyState> ClrStates;
        public NativeHashMap<int, int> ResourceId2MaterialId;

        public TextureInstancesGroup(int instanceCount, int keyframesCapacity,
            int texturePresetsCount, TextureRegistry textureRegistry)
        {
            TextureInstances = new NativeHashMap<int, TextureInstance>(instanceCount, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<int, ColorKeyState>(instanceCount, keyframesCapacity, Allocator.Persistent);
            ResourceId2MaterialId = new NativeHashMap<int, int>(texturePresetsCount, Allocator.Persistent);
            
            foreach (var (batchMaterialID, textureResourceId) in textureRegistry.BatchId2Indexes)
                ResourceId2MaterialId.Add(textureResourceId, (int)batchMaterialID.value);
        }

        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
            ResourceId2MaterialId.Dispose();
        }
    }
}