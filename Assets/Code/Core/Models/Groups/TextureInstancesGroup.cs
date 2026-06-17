using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Registries;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Resources;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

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
        public void AddInframe(int objectId, TextureInstance instance, float4 color)
        {
            TextureInstances.Add(objectId, instance);
            var colorState = new ColorKeyState(color);
            ClrStates.Add(objectId, colorState);
        }
        public void Remove(int objectId)
        {
            TextureInstances.Remove(objectId);
            ClrStates.Remove(objectId);
        }

        public void AddTextures(LevelResources levelResources, TextureRegistry textureRegistry)
        {
            foreach (var textureResource in levelResources.Textures)
            {
                var textureResourceId = textureResource.TextureResourceId;
                var materialId = textureRegistry.GetBatchMaterialID(textureResourceId);
                ResourceId2MaterialId.Add(textureResourceId, (int)materialId.value);
            }
        }
        public void AddTextures(GameResources gameResources, TextureRegistry textureRegistry)
        {
            for (var textureResourceId = 0; textureResourceId < gameResources.TexturePresets.Count; textureResourceId++)
            {
                var materialId = textureRegistry.GetBatchMaterialID(textureResourceId);
                ResourceId2MaterialId.Add(textureResourceId, (int)materialId.value);
            }
        }
        public void RemoveTextures(LevelResources levelResources)
        {
            foreach (var textureResource in levelResources.Textures)
            {
                var textureResourceId = textureResource.TextureResourceId;
                ResourceId2MaterialId.Remove(textureResourceId);
            }
        }
        public void RemoveTextures(GameResources gameResources)
        {
            for (var textureResourceId = 0; textureResourceId < gameResources.TexturePresets.Count; textureResourceId++)
            {
                ResourceId2MaterialId.Remove(textureResourceId);
            }
        }
        public void ClearTextures()
        {
            ResourceId2MaterialId.Clear();
        }

        public TextureInstancesGroup(int instancesCapacity, int keyframesCapacity,
            int texturePresetsCount)
        {
            TextureInstances = new NativeHashMap<int, TextureInstance>(instancesCapacity, Allocator.Persistent);
            ClrStates = new NativeListedHashMap<int, ColorKeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            ResourceId2MaterialId = new NativeHashMap<int, int>(texturePresetsCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureInstances.Dispose();
            ClrStates.Dispose();
            ResourceId2MaterialId.Dispose();
        }
    }
}