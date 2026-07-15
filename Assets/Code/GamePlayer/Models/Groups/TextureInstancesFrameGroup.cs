using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.Groups
{
    public struct TextureInstancesFrameGroup : IDisposable
    {
        // access by textureIndex (objectId => instanceIndex => textureInstanceIndex)
        
        public NativeArray<ColliderId> ColliderIds;
        public NativeArray<float4> TextureUVs;
        public NativeArray<int> MaterialIds;
        public NativeArray<float4x4> TextureColorMatrices;
        
        public NativeArray<bool> TextureVisibles;
        public NativeArray<float4x4> TextureMatrices;

        public TextureInstancesFrameGroup(int maxInstances)
        {
            ColliderIds = new NativeArray<ColliderId>(maxInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(maxInstances, Allocator.Persistent);
            TextureUVs = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            TextureColorMatrices = new NativeArray<float4x4>(maxInstances, Allocator.Persistent);

            TextureVisibles = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            TextureMatrices = new NativeArray<float4x4>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            ColliderIds.Dispose();
            MaterialIds.Dispose();
            TextureUVs.Dispose();
            TextureColorMatrices.Dispose();

            TextureVisibles.Dispose();
            TextureMatrices.Dispose();
        }
    }
}