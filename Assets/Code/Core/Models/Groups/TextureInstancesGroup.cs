using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Registries;
using BH.SDK.Models.Objects;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Core.Models.Groups
{
    public struct TextureInstancesGroup : IDisposable
    {
        public NativeHashMap<int, TextureInstance> TextureInstances;
        public NativeListedHashMap<int, ColorKeyState> ClrStates;
        public NativeHashMap<int, int> ResourceId2MaterialId;

        public void AddDefault(TextureObject textureObject, int framerate)
        {
            var textureInstance = new TextureInstance(textureObject);
            var clr = textureObject.Colors
                .Select(clr => new ColorKeyState(clr, framerate));
            
            TextureInstances.Add(textureObject.ObjectId, textureInstance);
            ClrStates.AddRange(textureObject.ObjectId, clr, textureObject.Colors.Count);
        }
        public void AddInframe(int objectId, TextureInstance instance, ColorKeyState color)
        {
            TextureInstances.Add(objectId, instance);
            ClrStates.Add(objectId, color);
        }
        public void Remove(int objectId)
        {
            TextureInstances.Remove(objectId);
            ClrStates.Remove(objectId);
        }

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