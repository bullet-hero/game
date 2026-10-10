using System;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using Unity.Collections;
using BH.Core.Utils;

namespace BH.Core.Models.Groups
{
    // The one place a half-open FrameSpan becomes an inclusive interval (NativeIntervalIndex matches [From,
    // To]): LastFrame, always valid since Duration >= 1. Every caller passes whole spans so no bare -1
    // appears elsewhere. Why the index is not the old interval tree: Docs/Architecture/NATIVE_COLLECTIONS.md

    public struct IdsGroup : IDisposable
    {
        public NativeIntervalIndex<ObjectId> Frame2Id;
        public NativeHashMap<ObjectId, ObjectId> Id2ParentId;
        public NativeHashSet<ObjectId> InframeIds;

        public NativeIntervalIndex<AudioId> Audio2Id;

        public void AddDefault(ObjectId objectId, ObjectId parentObjectId, in FrameSpan span)
        {
            Frame2Id.Add(span.StartFrame, span.LastFrame, objectId);
            Id2ParentId[objectId] = parentObjectId;
        }

        // Frame2Id answers "alive on frame N", so an object alive on no frame is not in it (no empty
        // interval), yet stays in Id2ParentId. Hence Frame2Id is not the roster: teardown reads
        // Instances.ObjectTypes.

        /// <summary> Registers an object that plays on no frame at all, i.e. one authored entirely
        /// outside its parent's span. </summary>
        public void AddDefault(ObjectId objectId, ObjectId parentObjectId)
        {
            Id2ParentId[objectId] = parentObjectId;
        }

        /// <summary> Re-points an already-added object at a new span, the way every editor edit that
        /// moves or resizes one has to. </summary>
        public void UpdateSpan(ObjectId objectId, in FrameSpan span)
        {
            Frame2Id.Update(span.StartFrame, span.LastFrame, objectId);
        }

        /// <summary> UpdateSpan's counterpart for an object that stopped playing on any frame at all,
        /// keeping its place in the hierarchy. </summary>
        public void ClearSpan(ObjectId objectId)
        {
            Frame2Id.Remove(objectId);
        }

        public void RemoveDefault(ObjectId objectId)
        {
            Frame2Id.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }

        // The teardown pair: dropping every span in one call is cheaper than n removals that each shift the
        // array. An INFRAME object never enters Frame2Id, so clearing it wholesale reaches level objects
        // only; Id2ParentId holds both kinds and is unlinked one id at a time. NATIVE_COLLECTIONS.md

        /// <summary> <see cref="RemoveDefault"/> for a whole-level teardown: leaves the span to
        /// <see cref="ClearSpans"/>, which drops every one of them at once. </summary>
        public void RemoveDefaultKeepSpan(ObjectId objectId)
        {
            Id2ParentId.Remove(objectId);
        }

        /// <summary> Drops every level object's span in one go. Inframe objects are untouched -
        /// they were never in the tree. </summary>
        public void ClearSpans()
        {
            Frame2Id.Clear();
        }

        public void ClearDefault()
        {
            Frame2Id.Clear();
            Id2ParentId.Clear();
        }

        public void AddInframe(ObjectId objectId, ObjectId parentObjectId)
        {
            InframeIds.Add(objectId);
            Id2ParentId[objectId] = parentObjectId;
        }

        public void RemoveInframe(ObjectId objectId)
        {
            InframeIds.Remove(objectId);
            Id2ParentId.Remove(objectId);
        }

        public void AddAudio(AudioId audioId, in FrameSpan span)
        {
            Audio2Id.Add(span.StartFrame, span.LastFrame, audioId);
        }

        /// <summary> Audio counterpart of UpdateSpan. </summary>
        public void UpdateAudioSpan(AudioId audioId, in FrameSpan span)
        {
            Audio2Id.Update(span.StartFrame, span.LastFrame, audioId);
        }

        public void RemoveAudio(AudioId audioId)
        {
            Audio2Id.Remove(audioId);
        }

        public void ClearAudio()
        {
            Audio2Id.Clear();
        }

        // The index's two write modes: Add appends unsorted (load = n appends and ONE sort here), Update and
        // Remove work in place. A query builds if pending, so forgetting this call is slow, not wrong.

        /// <summary> Sorts and indexes every object span added since the last call. </summary>
        public void RebuildObjects()
        {
            Frame2Id.Build();
        }

        /// <inheritdoc cref="RebuildObjects"/>
        public void RebuildAudios()
        {
            Audio2Id.Build();
        }

        public IdsGroup(int instancesCapacity, int inframeCapacity, int audioCapacity)
        {
            var allCapacity = instancesCapacity + inframeCapacity;
            Frame2Id = new NativeIntervalIndex<ObjectId>(instancesCapacity, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<ObjectId, ObjectId>(allCapacity, Allocator.Persistent);
            InframeIds = new NativeHashSet<ObjectId>(inframeCapacity, Allocator.Persistent);
            Audio2Id = new NativeIntervalIndex<AudioId>(audioCapacity, Allocator.Persistent);
        }

        /// <summary> Reserves the parent map for one level's objects. The interval indices are
        /// absent for the same reason Shrink leaves them: the vendored type exposes no capacity.
        /// </summary>
        public void EnsureCapacity(in LevelCapacityEstimate estimate)
        {
            RectInstancesGroup.EnsureMapCapacity(ref Id2ParentId, Id2ParentId.Count + estimate.Objects);
        }

        // The two interval trees are deliberately absent: NativeQuickIntervalTree is vendored
        // (vertoker.UnityIntervalTree) and exposes no trim, so shrinking them would mean rebuilding
        // them - which is the next level's own AddLevel doing it a second time.
        public void Shrink()
        {
            Id2ParentId.TrimExcess();
            InframeIds.TrimExcess();
        }

        public void Dispose()
        {
            Frame2Id.Dispose();
            Id2ParentId.Dispose();
            InframeIds.Dispose();
            Audio2Id.Dispose();
        }
    }
}