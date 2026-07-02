using System;
using BH.Core.Models.Ids;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.GamePlayer.Models.Groups
{
    public struct TextureInstancesFrameGroup : IDisposable
    {
        // access by textureIndex (objectId => instanceIndex => textureInstanceIndex)
        
        public NativeArray<float4> TextureColors;
        public NativeArray<float4> TextureUVs;
        public NativeArray<int> MaterialIds;
        public NativeArray<ColliderId> ColliderIds;
        
        public NativeArray<bool> TextureVisibles;
        public NativeArray<float4x4> TextureMatrices;

        public TextureInstancesFrameGroup(int maxInstances)
        {
            TextureColors = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            TextureUVs = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(maxInstances, Allocator.Persistent);
            ColliderIds = new NativeArray<ColliderId>(maxInstances, Allocator.Persistent);

            TextureVisibles = new NativeArray<bool>(maxInstances, Allocator.Persistent);
            TextureMatrices = new NativeArray<float4x4>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            TextureColors.Dispose();
            TextureUVs.Dispose();
            MaterialIds.Dispose();
            ColliderIds.Dispose();

            TextureVisibles.Dispose();
            TextureMatrices.Dispose();
        }
    }
}