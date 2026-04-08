using System;
using BH.Player.Components;
using BH.Shared;
using Core;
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
        
        public LevelPlayerData(int maxInstances, int seed)
        {
            MaxInstances = maxInstances;
            Noise = new FastNoise(seed);
            
            FrameIds = new NativeList<int>(maxInstances, Allocator.Persistent);
            FrameMapIndexes = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
            FrameParentIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            
            Transforms = new NativeArray<InstanceTransform>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameMapIndexes.Dispose();
            FrameParentIndexes.Dispose();
            Transforms.Dispose();
        }

        public void CalculateIndexes(LevelInstance level, int frame)
        {
            level.Frame2Id.Query(frame, ref FrameIds);

            FrameMapIndexes.Clear();
            for (var i = 0; i < FrameCount; i++)
                FrameMapIndexes.Add(FrameIds[i], i);
            
            for (var i = 0; i < FrameCount; i++)
            {
                var pid = level.Id2ParentId[FrameIds[i]];
                FrameParentIndexes[i] = pid == 0 ? -1 : FrameMapIndexes[pid];
            }
        }
    }
}