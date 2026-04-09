using System;
using BH.Player.Components;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Player
{
    /// <summary>
    /// Storage for player instance data
    /// </summary>
    public class LevelPlayerInstanceData : IDisposable
    {
        public readonly int MaxInstances;
     
        public NativeList<int> FrameIds;
        public NativeHashMap<int, int> FrameMapIndexes;
        public NativeArray<int> FrameParentIndexes;
        
        public int FrameCount => FrameIds.Length;
        public bool HasIds => FrameIds.Length > 0;
        
        public NativeArray<bool> VisibleMask;
        public NativeArray<InstanceTransform> Transforms;
        public NativeArray<float4> TexturesClr;
        public NativeArray<int> MaterialIds;
        
        public LevelPlayerInstanceData(LevelPlayerSettings settings)
        {
            MaxInstances = settings.MaxFrameInstances;
            
            FrameIds = new NativeList<int>(settings.MaxFrameInstances, Allocator.Persistent);
            FrameMapIndexes = new NativeHashMap<int, int>(settings.MaxFrameInstances, Allocator.Persistent);
            FrameParentIndexes = new NativeArray<int>(settings.MaxFrameInstances, Allocator.Persistent);
            
            VisibleMask = new NativeArray<bool>(settings.MaxFrameInstances, Allocator.Persistent);
            Transforms = new NativeArray<InstanceTransform>(settings.MaxFrameInstances, Allocator.Persistent);
            TexturesClr = new NativeArray<float4>(settings.MaxFrameInstances, Allocator.Persistent);
            MaterialIds = new NativeArray<int>(settings.TexturePresets.Count, Allocator.Persistent);
        }
        public void Dispose()
        {
            FrameIds.Dispose();
            FrameMapIndexes.Dispose();
            FrameParentIndexes.Dispose();
            
            VisibleMask.Dispose();
            Transforms.Dispose();
            TexturesClr.Dispose();
            MaterialIds.Dispose();
        }
    }
}