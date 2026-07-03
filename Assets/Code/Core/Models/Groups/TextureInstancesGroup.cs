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
        public NativeListedHashMap<int, Color4X4KeyState> ColorStates;
        public NativeListedHashMap<int, Float4KeyState> UVStates;
        
        public NativeHashMap<int, int> ResourceId2MaterialId;
        public NativeHashMap<int, float4> ResourceId2DefaultUV;

        public void AddDefault(TextureObject textureObject, int framerate)
        {
            var textureInstance = new TextureInstance(textureObject);
            var color4X4States = textureObject.Colors
                .Select(color => new Color4X4KeyState(color, framerate));
            var uvStates = textureObject.UVs
                .Select(uv => new Float4KeyState(uv, framerate));
            
            TextureInstances.Add(textureObject.ObjectId, textureInstance);
            ColorStates.AddRange(textureObject.ObjectId, color4X4States, textureObject.Colors.Count);
            UVStates.AddRange(textureObject.ObjectId, uvStates, textureObject.UVs.Count);
        }
        public void AddInframe(int objectId, TextureInstance instance, float4 color)
        {
            TextureInstances.Add(objectId, instance);
            var colorState = Color4X4KeyState.GetDefault(color);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        public void AddInframe(int objectId, TextureInstance instance, float4x4 colors)
        {
            TextureInstances.Add(objectId, instance);
            var colorState = Color4X4KeyState.GetDefault(colors);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        public void Remove(int objectId)
        {
            TextureInstances.Remove(objectId);
            ColorStates.Remove(objectId);
            UVStates.Remove(objectId);
        }

        public void AddTextures(LevelResources levelResources, TextureRegistry textureRegistry)
        {
            foreach (var textureResource in levelResources.Textures)
            {
                var textureResourceId = textureResource.TextureResourceId;
                var defaultUV = textureRegistry.GetTextureUV(textureResourceId);
                var materialId = textureRegistry.GetBatchMaterialID(textureResourceId);
                ResourceId2MaterialId.Add(textureResourceId, (int)materialId.value);
                ResourceId2DefaultUV.Add(textureResourceId, defaultUV);
            }
        }
        public void AddTextures(GameResources gameResources, TextureRegistry textureRegistry)
        {
            for (var textureResourceId = 0; textureResourceId < gameResources.TexturePresetsCount; textureResourceId++)
            {
                var materialId = textureRegistry.GetBatchMaterialID(textureResourceId);
                var defaultUV = textureRegistry.GetTextureUV(textureResourceId);
                ResourceId2MaterialId.Add(textureResourceId, (int)materialId.value);
                ResourceId2DefaultUV.Add(textureResourceId, defaultUV);
            }
        }
        public void RemoveTextures(LevelResources levelResources)
        {
            foreach (var textureResource in levelResources.Textures)
            {
                var textureResourceId = textureResource.TextureResourceId;
                ResourceId2MaterialId.Remove(textureResourceId);
                ResourceId2DefaultUV.Remove(textureResourceId);
            }
        }
        public void RemoveTextures(GameResources gameResources)
        {
            for (var textureResourceId = 0; textureResourceId < gameResources.TexturePresetsCount; textureResourceId++)
            {
                ResourceId2MaterialId.Remove(textureResourceId);
                ResourceId2DefaultUV.Remove(textureResourceId);
            }
        }
        public void ClearTextures()
        {
            ResourceId2MaterialId.Clear();
            ResourceId2DefaultUV.Clear();
        }

        public TextureInstancesGroup(int instancesCapacity, int keyframesCapacity,
            int texturePresetsCount)
        {
            TextureInstances = new NativeHashMap<int, TextureInstance>(instancesCapacity, Allocator.Persistent);
            ColorStates = new NativeListedHashMap<int, Color4X4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            UVStates = new NativeListedHashMap<int, Float4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            
            ResourceId2MaterialId = new NativeHashMap<int, int>(texturePresetsCount, Allocator.Persistent);
            ResourceId2DefaultUV = new NativeHashMap<int, float4>(texturePresetsCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureInstances.Dispose();
            ColorStates.Dispose();
            UVStates.Dispose();
            
            ResourceId2MaterialId.Dispose();
            ResourceId2DefaultUV.Dispose();
        }
    }
}