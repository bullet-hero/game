using System;
using BH.Player.Components;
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
        
        public NativeList<int> FrameIds;
        public NativeHashMap<int, int> FrameMapIndexes;
        public NativeArray<int> FrameParentIndexes;
        
        public int FrameCount => FrameIds.Length;
        public bool HasIds => FrameIds.Length > 0;
        
        public NativeArray<InstanceTransform> Transforms;
        public NativeArray<float4> TexturesClr;
        public NativeArray<int> MaterialIds;
        
        public ThemeMatrix ThemeMatrix;
        public NativeList<int> TextureIndex2MaterialId;
        
        public LevelPlayerData(LevelPlayerSettings settings, int seed)
        {
            MaxInstances = settings.MaxFrameInstances;
            Noise = new FastNoise(seed);
            
            FrameIds = new NativeList<int>(settings.MaxFrameInstances, Allocator.Persistent);
            FrameMapIndexes = new NativeHashMap<int, int>(settings.MaxFrameInstances, Allocator.Persistent);
            FrameParentIndexes = new NativeArray<int>(settings.MaxFrameInstances, Allocator.Persistent);
            
            Transforms = new NativeArray<InstanceTransform>(settings.MaxFrameInstances, Allocator.Persistent);
            TexturesClr = new NativeArray<float4>(settings.MaxFrameInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(settings.TexturePresets.Count, Allocator.Persistent);

            ThemeMatrix = ThemeMatrix.Default;
            TextureIndex2MaterialId = new NativeList<int>(settings.TexturePresets.Count, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameMapIndexes.Dispose();
            FrameParentIndexes.Dispose();
            
            Transforms.Dispose();
            TexturesClr.Dispose();
            MaterialIds.Dispose();
            
            TextureIndex2MaterialId.Dispose();
        }
    }
}