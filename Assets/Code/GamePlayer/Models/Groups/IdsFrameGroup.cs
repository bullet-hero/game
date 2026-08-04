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

        // How many instances the frame actually demanded, before clamping to the current capacity.
        // Always >= the matching XxxCount above; a difference means objects were dropped this frame
        // and the capacity has to grow (see LevelPlayer.Simulate).
        public int RequiredInstanceCount { get => Counts[RequiredRectIndex]; set => Counts[RequiredRectIndex] = value; }
        public int RequiredTextureInstanceCount { get => Counts[RequiredTextureIndex]; set => Counts[RequiredTextureIndex] = value; }
        public int RequiredEffectInstanceCount { get => Counts[RequiredEffectIndex]; set => Counts[RequiredEffectIndex] = value; }
        public int RequiredTextInstanceCount { get => Counts[RequiredTextIndex]; set => Counts[RequiredTextIndex] = value; }
        public int RequiredAudioTrackCount { get => Counts[RequiredAudioTrackIndex]; set => Counts[RequiredAudioTrackIndex] = value; }

        public NativeArray<int> Counts;

        /// <summary>Object ids in current frame</summary>
        public NativeArray<ObjectId> Ids;

        /// <summary>Audio ids in current frame</summary>
        public NativeArray<AudioId> AudioIds;

        /// <summary>Self-growing scratch buffer BuildIdsJob queries the interval trees into, before
        /// copying whatever fits into the fixed-size Ids/AudioIds above. Never read outside that job -
        /// its only other purpose is reporting the exact per-frame demand.</summary>
        public NativeList<ObjectId> QueryScratch;
        public NativeList<AudioId> AudioQueryScratch;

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

        // Capacities are read back off the containers themselves, not stored separately - the whole
        // group is reallocated when a capacity changes, so the arrays are always the truth.
        public int InstancesCapacity => Ids.Length;
        public int TexturesCapacity => TextureIndex2Index.Length;
        public int EffectsCapacity => EffectIndex2Index.Length;
        public int TextsCapacity => TextIndex2Index.Length;
        public int TracksCapacity => AudioIds.Length;

        /// <summary> Did the last built frame demand more than the current capacity in any of the
        /// dense index spaces? True means objects were dropped from that frame. </summary>
        public bool HasOverflow => RequiredInstanceCount > InstancesCapacity
                                   || RequiredTextureInstanceCount > TexturesCapacity
                                   || RequiredEffectInstanceCount > EffectsCapacity
                                   || RequiredTextInstanceCount > TextsCapacity
                                   || RequiredAudioTrackCount > TracksCapacity;

        public const int RectIndex = 0;
        public const int TextureIndex = 1;
        public const int EffectIndex = 2;
        public const int TextIndex = 3;
        public const int AudioTrackIndex = 4;
        public const int RequiredRectIndex = 5;
        public const int RequiredTextureIndex = 6;
        public const int RequiredEffectIndex = 7;
        public const int RequiredTextIndex = 8;
        public const int RequiredAudioTrackIndex = 9;
        public const int CountsCount = 10;

        public IdsFrameGroup(FrameCapacities capacities)
        {
            var maxInstances = capacities.Instances;

            Counts = new NativeArray<int>(CountsCount, Allocator.Persistent);
            Ids = new NativeArray<ObjectId>(maxInstances, Allocator.Persistent);
            AudioIds = new NativeArray<AudioId>(capacities.Tracks, Allocator.Persistent);
            QueryScratch = new NativeList<ObjectId>(maxInstances, Allocator.Persistent);
            AudioQueryScratch = new NativeList<AudioId>(capacities.Tracks, Allocator.Persistent);
            Id2Index = new NativeHashMap<ObjectId, int>(maxInstances, Allocator.Persistent);
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);

            // Index2X maps live in the frame index space (one slot per instance), while the
            // XIndex2Index maps live in their own dense space and follow that family's capacity.
            Index2TextureIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            TextureIndex2Index = new NativeArray<int>(capacities.Textures, Allocator.Persistent);
            Index2EffectIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            EffectIndex2Index = new NativeArray<int>(capacities.Effects, Allocator.Persistent);
            Index2TextIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            TextIndex2Index = new NativeArray<int>(capacities.Texts, Allocator.Persistent);
        }
        public void Dispose()
        {
            Counts.Dispose();
            Ids.Dispose();
            AudioIds.Dispose();
            QueryScratch.Dispose();
            AudioQueryScratch.Dispose();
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
