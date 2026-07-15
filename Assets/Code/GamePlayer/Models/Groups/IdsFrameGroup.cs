using System;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct IdsFrameGroup : IDisposable
    {
        /// <summary> How many instances in current frame rn. It's Reserved + Core + Inframes </summary>
        public int InstanceCount { get => Counts[RectIndex]; set => Counts[RectIndex] = value; }
        public int TextureInstanceCount { get => Counts[TextureIndex]; set => Counts[TextureIndex] = value; }
        public int EffectInstanceCount { get => Counts[EffectIndex]; set => Counts[EffectIndex] = value; }
        public int TextInstanceCount { get => Counts[TextIndex]; set => Counts[TextIndex] = value; }
        public int AudioTrackCount { get => Counts[AudioTrackIndex]; set => Counts[AudioTrackIndex] = value; }
        
        public NativeArray<int> Counts;
        
        /// <summary>Object ids in current frame</summary>
        public NativeArray<ObjectId> Ids;
        
        /// <summary>Audio ids in current frame</summary>
        public NativeArray<AudioId> AudioIds;
        
        /// <summary>Converter from objectId to frameIndex for frame</summary>
        public NativeHashMap<ObjectId, int> Id2Index;
        
        /// <summary>Converter from frameIndex to parentFrameIndex, build parallel in job</summary>
        public NativeArray<int> ParentFrameIndexes;
        
        /// <summary>Converter from frameIndex to textureInstanceIndex for frame</summary>
        public NativeArray<int> Index2TextureIndex;
        /// <summary>Converter from textureInstanceIndex to frameIndex for frame</summary>
        public NativeArray<int> TextureIndex2Index;
        
        /// <summary>Converter from frameIndex to effectInstanceIndex for frame</summary>
        public NativeArray<int> Index2EffectIndex;
        /// <summary>Converter from effectInstanceIndex to frameIndex for frame</summary>
        public NativeArray<int> EffectIndex2Index;
        
        /// <summary>Converter from frameIndex to textInstanceIndex for frame</summary>
        public NativeArray<int> Index2TextIndex;
        /// <summary>Converter from textInstanceIndex to frameIndex for frame</summary>
        public NativeArray<int> TextIndex2Index;
        
        public bool HasIds => InstanceCount > FrameIndex.Reserved;
        public bool HasAudioIds => AudioTrackCount > 0;

        public const int RectIndex = 0;
        public const int TextureIndex = 1;
        public const int EffectIndex = 2;
        public const int TextIndex = 3;
        public const int AudioTrackIndex = 4;
        public const int CountsCount = 5;
        
        public IdsFrameGroup(int maxInstances, int maxTracks)
        {
            Counts = new NativeArray<int>(CountsCount, Allocator.Persistent);
            Ids = new NativeArray<ObjectId>(maxInstances, Allocator.Persistent);
            AudioIds = new NativeArray<AudioId>(maxTracks, Allocator.Persistent);
            Id2Index = new NativeHashMap<ObjectId, int>(maxInstances, Allocator.Persistent);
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
            Id2Index.Dispose();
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