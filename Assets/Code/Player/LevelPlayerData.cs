using System;
using System.Collections.Generic;
using System.ComponentModel;
using BH.Shared;
using Core.Models;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player
{
    public class LevelPlayerData : IDisposable
    {
        public readonly int MaxInstances;
        public readonly FastNoise Noise;
        
        public NativeList<int> Ids;
        
        public NativeArray<float3> Pos;
        public NativeArray<float> Rot;
        public NativeArray<float2> Sca;
        
        public LevelPlayerData(int maxInstances, int seed)
        {
            MaxInstances = maxInstances;
            Noise = new FastNoise(seed);
            
            Ids = new NativeList<int>(maxInstances, Allocator.Persistent);
            
            Pos = new NativeArray<float3>(maxInstances, Allocator.Persistent);
            Rot = new NativeArray<float>(maxInstances, Allocator.Persistent);
            Sca = new NativeArray<float2>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            Ids.Dispose();
            Pos.Dispose();
            Rot.Dispose();
            Sca.Dispose();
        }
    }
}