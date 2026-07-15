using System;
using System.Linq;
using BH.Core.Models.Instances;
using BH.Core.Models.KeyStates;
using BH.Core.Services.Registries;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.Shared.Collections;
using Unity.Collections;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Models.Groups
{
    public struct TextureInstancesGroup : IDisposable
    {
        public NativeHashMap<ObjectId, TextureResourceId> Textures;
        public NativeHashMap<ObjectId, ColliderId> Colliders;
        public NativeListedHashMap<ObjectId, Color4X4KeyState> ColorStates;
        public NativeListedHashMap<ObjectId, Float4KeyState> UVStates;
        
        public NativeHashMap<TextureResourceId, int> ResourceId2MaterialId;
        public NativeHashMap<TextureResourceId, float4> ResourceId2DefaultUV;

        public void AddDefault(TextureObject textureObject, int framerate)
        {
            var color4X4States = textureObject.Colors
                .Select(color => new Color4X4KeyState(color, framerate));
            var uvStates = textureObject.UVs
                .Select(uv => new Float4KeyState(uv, framerate));
            
            Textures.Add(textureObject.ObjectId, textureObject.TextureResourceId);
            Colliders.Add(textureObject.ObjectId, textureObject.ColliderId);
            ColorStates.AddRange(textureObject.ObjectId, color4X4States, textureObject.Colors.Count);
            UVStates.AddRange(textureObject.ObjectId, uvStates, textureObject.UVs.Count);
        }
        public void AddInframe(ObjectId objectId, TextureResourceId textureResourceId, float4 color)
        {
            Textures.Add(objectId, textureResourceId);
            Colliders.Add(objectId, ColliderId.Null); // collision supported only for core textures
            var colorState = Color4X4KeyState.GetDefault(color);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        public void AddInframe(ObjectId objectId, TextureResourceId textureResourceId, float4x4 colors)
        {
            Textures.Add(objectId, textureResourceId);
            Colliders.Add(objectId, ColliderId.Null); // collision supported only for core textures
            var colorState = Color4X4KeyState.GetDefault(colors);
            ColorStates.Add(objectId, colorState);
            UVStates.AddRange(objectId);
        }
        public void Remove(ObjectId objectId)
        {
            Textures.Remove(objectId);
            Colliders.Remove(objectId);
            ColorStates.Remove(objectId);
            UVStates.Remove(objectId);
        }

        public void AddTextures(LevelResources levelResources, TextureRegistry textureRegistry)
        {
            foreach (var textureResource in levelResources.Textures)
            {
                var defaultUV = textureRegistry.GetTextureUV(textureResource.TextureResourceId);
                var materialId = textureRegistry.GetBatchMaterialID(textureResource.TextureResourceId);
                ResourceId2MaterialId.Add(textureResource.TextureResourceId, (int)materialId.value);
                ResourceId2DefaultUV.Add(textureResource.TextureResourceId, defaultUV);
            }
        }
        public void AddTextures(GameResources gameResources, TextureRegistry textureRegistry)
        {
            for (var textureResourceIndex = 0; textureResourceIndex < gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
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
                ResourceId2MaterialId.Remove(textureResource.TextureResourceId);
                ResourceId2DefaultUV.Remove(textureResource.TextureResourceId);
            }
        }
        public void RemoveTextures(GameResources gameResources)
        {
            for (var textureResourceIndex = 0; textureResourceIndex < gameResources.TexturePresetsCount; textureResourceIndex++)
            {
                var textureResourceId = GameResources.GetTextureResourceId(textureResourceIndex);
                ResourceId2MaterialId.Remove(textureResourceId);
                ResourceId2DefaultUV.Remove(textureResourceId);
            }
        }
        public void ClearTextures()
        {
            ResourceId2MaterialId.Clear();
            ResourceId2DefaultUV.Clear();
        }

        public TextureInstancesGroup(int instancesCapacity, int keyframesCapacity, int texturePresetsCount)
        {
            Textures = new NativeHashMap<ObjectId, TextureResourceId>(instancesCapacity, Allocator.Persistent);
            Colliders = new NativeHashMap<ObjectId, ColliderId>(instancesCapacity, Allocator.Persistent);
            ColorStates = new NativeListedHashMap<ObjectId, Color4X4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            UVStates = new NativeListedHashMap<ObjectId, Float4KeyState>(instancesCapacity, keyframesCapacity, Allocator.Persistent);
            
            ResourceId2MaterialId = new NativeHashMap<TextureResourceId, int>(texturePresetsCount, Allocator.Persistent);
            ResourceId2DefaultUV = new NativeHashMap<TextureResourceId, float4>(texturePresetsCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            Textures.Dispose();
            Colliders.Dispose();
            ColorStates.Dispose();
            UVStates.Dispose();
            
            ResourceId2MaterialId.Dispose();
            ResourceId2DefaultUV.Dispose();
        }
    }
}