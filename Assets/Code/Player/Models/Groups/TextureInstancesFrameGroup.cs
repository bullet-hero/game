using System;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player.Models.Groups
{
    public struct TextureInstancesFrameGroup : IDisposable
    {
        // access by textureIndex (objectId => instanceIndex => textureInstanceIndex)
        
        public NativeArray<float4> TexturesClr;
        public NativeArray<int> MaterialIds;

        public TextureInstancesFrameGroup(int maxInstances)
        {
            TexturesClr = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            TexturesClr.Dispose();
            MaterialIds.Dispose();
        }
    }
}