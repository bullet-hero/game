using System;
using BH.Core.Models.Primitives;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using Unity.Collections;

namespace BH.GamePlayer.Models.Groups
{
    public struct IdsFrameGroup : IDisposable
    {
        /// <summary> How many instances in current frame rn. It's Reserved + Core + Inframes </summary>
        public int InstanceCount { get => Counts[RectIndex]; set => Counts[RectIndex] = value; }
        public int ShapeOpaqueCount { get => Counts[ShapeOpaqueIndex]; set => Counts[ShapeOpaqueIndex] = value; }
        public int ShapeTransparentCount { get => Counts[ShapeTransparentIndex]; set => Counts[ShapeTransparentIndex] = value; }
        public int EffectInstanceCount { get => Counts[EffectIndex]; set => Counts[EffectIndex] = value; }
        public int TextInstanceCount { get => Counts[TextIndex]; set => Counts[TextIndex] = value; }
        public int AudioTrackCount { get => Counts[AudioTrackIndex]; set => Counts[AudioTrackIndex] = value; }

        /// <summary> Shapes alive this frame across both pools. NOT a range: the two pools sit at
        /// opposite ends of one index space, so iterating [0, this) walks empty transparent slots and
        /// misses live ones. Use the two ranges below. </summary>
        public int ShapeInstanceCount => ShapeOpaqueCount + ShapeTransparentCount;

        // How many instances the frame actually demanded, before clamping to the current capacity.
        // Always >= the matching XxxCount above; a difference means objects were dropped this frame
        // and the capacity has to grow (see LevelPlayer.Simulate).
        public int RequiredInstanceCount { get => Counts[RequiredRectIndex]; set => Counts[RequiredRectIndex] = value; }
        public int RequiredShapeOpaqueCount { get => Counts[RequiredShapeOpaqueIndex]; set => Counts[RequiredShapeOpaqueIndex] = value; }
        public int RequiredShapeTransparentCount { get => Counts[RequiredShapeTransparentIndex]; set => Counts[RequiredShapeTransparentIndex] = value; }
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

        // Only the opaque pool is collected and sorted. The transparent one is handed its indices in
        // arrival order as it always was, because Entities Graphics re-sorts that archetype by depth
        // anyway (DepthSorted_Tag) - any batching order built here would not survive it, and building
        // it would cost a sort per frame for nothing.

        /// <summary>Scratch BuildIdsJob collects this frame's opaque shapes into, then sorts by
        /// (material, mesh) before handing out dense indices. Never read outside that job.</summary>
        public NativeList<ShapeBatchOrder> ShapeOpaqueOrder;

        /// <summary>Converter from objectId to frameIndex for frame</summary>
        public NativeHashMap<ObjectId, int> Id2Index;

        /// <summary>Converter from frameIndex to parentFrameIndex, build parallel in job</summary>
        public NativeArray<int> ParentFrameIndexes;

        /// <summary>Converter from frameIndex to shapeInstanceIndex for frame</summary>
        public NativeArray<int> Index2ShapeIndex;
        /// <summary>Converter from shapeInstanceIndex to frameIndex for frame</summary>
        public NativeArray<int> ShapeIndex2Index;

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

        // The shape index space is PARTITIONED, not shared: opaque slots occupy
        // [0, ShapesOpaqueCapacity) and transparent ones [ShapesOpaqueCapacity, ShapesCapacity).
        // The split exists because the two pools have different entity archetypes - the transparent
        // prototype carries Entities Graphics' DepthSorted_Tag and the opaque one must not - and an
        // archetype is fixed at prototype creation, so a shape picks its pool by picking an index.
        //
        // The consequence every consumer has to respect: there is no single [0, count) loop over
        // shapes any more. Anything walking shapes - collision above all - must walk BOTH ranges, and
        // getting it wrong is silent: transparent objects simply stop being collidable.

        /// <summary> First index of the transparent pool inside the shared shape index space. </summary>
        public int ShapeTransparentBase => ShapesOpaqueCapacity;

        /// <summary> One past the last live opaque slot. </summary>
        public int ShapeOpaqueEnd => ShapeOpaqueCount;

        /// <summary> One past the last live transparent slot. </summary>
        public int ShapeTransparentEnd => ShapesOpaqueCapacity + ShapeTransparentCount;

        /// <summary> The whole partition as one blittable value, for jobs and iteration. </summary>
        public ShapeIndexSpace ShapeSpace =>
            new(ShapeOpaqueEnd, ShapeTransparentBase, ShapeTransparentEnd);

        // Capacities are read back off the containers themselves, not stored separately - the whole
        // group is reallocated when a capacity changes, so the arrays are always the truth. The one
        // exception is the opaque half, which is a partition boundary rather than an array length and
        // therefore has to be carried.
        public int InstancesCapacity => Ids.Length;
        public int ShapesOpaqueCapacity { get; private set; }
        public int ShapesTransparentCapacity => ShapeIndex2Index.Length - ShapesOpaqueCapacity;
        public int ShapesCapacity => ShapeIndex2Index.Length;
        public int EffectsCapacity => EffectIndex2Index.Length;
        public int TextsCapacity => TextIndex2Index.Length;
        public int TracksCapacity => AudioIds.Length;

        /// <summary> Did the last built frame demand more than the current capacity in any of the
        /// dense index spaces? True means objects were dropped from that frame. </summary>
        public bool HasOverflow => RequiredInstanceCount > InstancesCapacity
                                   || RequiredShapeOpaqueCount > ShapesOpaqueCapacity
                                   || RequiredShapeTransparentCount > ShapesTransparentCapacity
                                   || RequiredEffectInstanceCount > EffectsCapacity
                                   || RequiredTextInstanceCount > TextsCapacity
                                   || RequiredAudioTrackCount > TracksCapacity;

        public const int RectIndex = 0;
        public const int ShapeOpaqueIndex = 1;
        public const int ShapeTransparentIndex = 2;
        public const int EffectIndex = 3;
        public const int TextIndex = 4;
        public const int AudioTrackIndex = 5;
        public const int RequiredRectIndex = 6;
        public const int RequiredShapeOpaqueIndex = 7;
        public const int RequiredShapeTransparentIndex = 8;
        public const int RequiredEffectIndex = 9;
        public const int RequiredTextIndex = 10;
        public const int RequiredAudioTrackIndex = 11;
        public const int CountsCount = 12;

        public IdsFrameGroup(FrameCapacities capacities)
        {
            var maxInstances = capacities.Instances;

            ShapesOpaqueCapacity = capacities.ShapesOpaque;

            Counts = new NativeArray<int>(CountsCount, Allocator.Persistent);
            Ids = new NativeArray<ObjectId>(maxInstances, Allocator.Persistent);
            AudioIds = new NativeArray<AudioId>(capacities.Tracks, Allocator.Persistent);
            QueryScratch = new NativeList<ObjectId>(maxInstances, Allocator.Persistent);
            AudioQueryScratch = new NativeList<AudioId>(capacities.Tracks, Allocator.Persistent);
            ShapeOpaqueOrder = new NativeList<ShapeBatchOrder>(capacities.ShapesOpaque, Allocator.Persistent);
            Id2Index = new NativeHashMap<ObjectId, int>(maxInstances, Allocator.Persistent);
            ParentFrameIndexes = new NativeArray<int>(maxInstances, Allocator.Persistent);

            // Index2X maps live in the frame index space (one slot per instance), while the
            // XIndex2Index maps live in their own dense space and follow that family's capacity.
            Index2ShapeIndex = new NativeArray<int>(maxInstances, Allocator.Persistent);
            ShapeIndex2Index = new NativeArray<int>(capacities.ShapesTotal, Allocator.Persistent);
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
            ShapeOpaqueOrder.Dispose();
            Id2Index.Dispose();
            ParentFrameIndexes.Dispose();

            Index2ShapeIndex.Dispose();
            ShapeIndex2Index.Dispose();
            Index2EffectIndex.Dispose();
            EffectIndex2Index.Dispose();
            Index2TextIndex.Dispose();
            TextIndex2Index.Dispose();
        }
    }
}
