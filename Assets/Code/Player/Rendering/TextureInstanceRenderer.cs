using System;
using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace BH.Player.Rendering
{
    public class TextureInstanceRenderer : IDisposable
    {
        public int EntityCount;
        public NativeArray<Entity> Entities;
        public NativeArray<float3> Pos;
        public NativeArray<quaternion> Rot;
        public NativeArray<float3> Sca;
        public NativeArray<float4> Clr;

        public TextureInstanceRenderer(int entityCount)
        {
            EntityCount = entityCount;
            Entities = new NativeArray<Entity>(entityCount, Allocator.Persistent);
            Pos = new NativeArray<float3>(entityCount, Allocator.Persistent);
            Rot = new NativeArray<quaternion>(entityCount, Allocator.Persistent);
            Sca = new NativeArray<float3>(entityCount, Allocator.Persistent);
            Clr = new NativeArray<float4>(entityCount, Allocator.Persistent);
        }
        public void Dispose()
        {
            Entities.Dispose();
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
            Clr.Dispose();
        }
    }
}