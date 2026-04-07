using System;
using BH.Shared;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player
{
    public class LevelPlayerData : IDisposable
    {
        public readonly int MaxInstances;
        public readonly FastNoise Noise;
        
        public NativeList<int> FrameIds;
        
        public NativeArray<float2> Pos;
        public NativeArray<float> Rot;
        public NativeArray<float2> Sca;
        
        public int FrameCount => FrameIds.Length;
        public bool HasIds => FrameIds.Length > 0;
        
        public LevelPlayerData(int maxInstances, int seed)
        {
            MaxInstances = maxInstances;
            Noise = new FastNoise(seed);
            
            FrameIds = new NativeList<int>(maxInstances, Allocator.Persistent);
            
            Pos = new NativeArray<float2>(maxInstances, Allocator.Persistent);
            Rot = new NativeArray<float>(maxInstances, Allocator.Persistent);
            Sca = new NativeArray<float2>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
        }
    }
}