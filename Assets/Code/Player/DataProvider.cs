using Unity.Collections;
using Unity.Entities;
using Unity.Mathematics;

namespace BH.Player
{
    public class DataProvider
    {
        public int EntityCount;
        public NativeArray<Entity> Entities;
        public NativeArray<float3> Pos;
        public NativeArray<quaternion> Rot;
        public NativeArray<float3> Sca;
        public NativeArray<float4> Clr;

        public DataProvider(int entityCount)
        {
            EntityCount = entityCount;
            Entities = new NativeArray<Entity>(entityCount, Allocator.Persistent);
            Pos = new NativeArray<float3>(entityCount, Allocator.Persistent);
            Rot = new NativeArray<quaternion>(entityCount, Allocator.Persistent);
            Sca = new NativeArray<float3>(entityCount, Allocator.Persistent);
            Clr = new NativeArray<float4>(entityCount, Allocator.Persistent);
        }
    }
}