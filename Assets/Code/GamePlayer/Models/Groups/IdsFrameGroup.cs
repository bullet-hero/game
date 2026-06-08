using System;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct IdsFrameGroup : IDisposable
    {
        public int InstanceCount { get => Counts[InstanceIndex]; set => Counts[InstanceIndex] = value; }
        public int TextureInstanceCount { get => Counts[TextureInstanceIndex]; set => Counts[TextureInstanceIndex] = value; }
        public int EffectInstanceCount { get => Counts[EffectInstanceIndex]; set => Counts[EffectInstanceIndex] = value; }
        public int TextInstanceCount { get => Counts[TextInstanceIndex]; set => Counts[TextInstanceIndex] = value; }
        public int AudioTrackCount { get => Counts[AudioTrackIndex]; set => Counts[AudioTrackIndex] = value; }
        
        public NativeArray<int> Counts;
        
        /// <summary>Object ids in current frame</summary>
        public NativeArray<int> Ids;
        
        /// <summary>Audio ids in current frame</summary>
        public NativeArray<int> AudioIds;
        
        /// <summary>Converter from objectId to instanceIndex for frame</summary>
        public NativeHashMap<int, int> Id2InstanceIndex;
        
        /// <summary>Converter from frameIndex to parentFrameIndex, build in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        
        /// <summary>Converter from instanceIndex to textureInstanceIndex for frame</summary>
        public NativeArray<int> Index2TextureIndex;
        /// <summary>Converter from textureInstanceIndex to instanceIndex for frame</summary>
        public NativeArray<int> TextureIndex2Index;
        
        /// <summary>Converter from instanceIndex to effectInstanceIndex for frame</summary>
        public NativeArray<int> Index2EffectIndex;
        /// <summary>Converter from effectInstanceIndex to instanceIndex for frame</summary>
        public NativeArray<int> EffectIndex2Index;
        
        /// <summary>Converter from instanceIndex to textInstanceIndex for frame</summary>
        public NativeArray<int> Index2TextIndex;
        /// <summary>Converter from textInstanceIndex to instanceIndex for frame</summary>
        public NativeArray<int> TextIndex2Index;
        
        public bool HasIds => InstanceCount > 0;
        public bool HasAudioIds => AudioTrackCount > 0;

        public const int InstanceIndex = 0;
        public const int TextureInstanceIndex = 1;
        public const int EffectInstanceIndex = 2;
        public const int TextInstanceIndex = 3;
        public const int AudioTrackIndex = 4;
        public const int CountsCount = 5;
        
        public IdsFrameGroup(int maxInstances, int maxTracks)
        {
            Counts = new NativeArray<int>(CountsCount, Allocator.Persistent);
            Ids = new NativeArray<int>(maxInstances, Allocator.Persistent);
            AudioIds = new NativeArray<int>(maxTracks, Allocator.Persistent);
            Id2InstanceIndex = new NativeHashMap<int, int>(maxInstances, Allocator.Persistent);
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);
            
            Index2TextureIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            TextureIndex2Index = new NativeArray<int>(maxInstances, Allocator.Persistent);
            Index2EffectIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            EffectIndex2Index = new NativeArray<int>(maxInstances, Allocator.Persistent);
            Index2TextIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            TextIndex2Index = new NativeArray<int>(maxInstances, Allocator.Persistent);
        }
        public void Dispose()
        {
            Counts.Dispose();
            Ids.Dispose();
            AudioIds.Dispose();
            Id2InstanceIndex.Dispose();
            ParentFrameIndexes.Dispose();
            
            Index2TextureIndex.Dispose();
            TextureIndex2Index.Dispose();
            Index2EffectIndex.Dispose();
            EffectIndex2Index.Dispose();
            Index2TextIndex.Dispose();
            TextIndex2Index.Dispose();
        }
    }
}