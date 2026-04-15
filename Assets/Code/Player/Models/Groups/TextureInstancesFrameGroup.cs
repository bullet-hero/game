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

        public TextureInstancesFrameGroup(int maxInstances, int texturePresetsCount)
        {
            TexturesClr = new NativeArray<float4>(maxInstances, Allocator.Persistent);
            // TODO make this NativeList and add custom textures support
            MaterialIds = new NativeArray<int>(texturePresetsCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            TexturesClr.Dispose();
            MaterialIds.Dispose();
        }
    }
}