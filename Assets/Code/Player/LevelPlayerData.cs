using System;
using BH.Player.Components;
using BH.Player.Math;
using BH.Shared;
using BHSDK.Models.Objects;
using Core;
using Core.Math;
using Core.Models;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player
{
    public class LevelPlayerData : IDisposable
    {
        public readonly int MaxInstances;
        public readonly FastNoise Noise;
        
        public NativeList<int> FrameIds;
        public NativeHashMap<int, int> FrameMapIndexes;
        public NativeArray<int> FrameParentIndexes;
        
        public int FrameCount => FrameIds.Length;
        public bool HasIds => FrameIds.Length > 0;
        
        public NativeArray<InstanceTransform> Transforms;
        public NativeArray<float4> TexturesClr;
        
        public ThemeMatrix ThemeMatrix;
        
        public LevelPlayerData(int maxInstances, int seed)
        {
            MaxInstances = maxInstances;
            Noise = new FastNoise(seed);
            
            FrameIds = new NativeList<int>(maxInstances, Allocator.Persistent);
            FrameMapIndexes = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
            FrameParentIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            
            Transforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
            TexturesClr = new NativeArray<float4>(maxInstances, Allocator.Persistent);

            ThemeMatrix = ThemeMatrix.Default;
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameMapIndexes.Dispose();
            FrameParentIndexes.Dispose();
            
            Transforms.Dispose();
            TexturesClr.Dispose();
        }
    }
}