using System;
using BH.SDK.Models.Primitives;
using Unity.Collections;
using vertoker.UnityIntervalTree.Native;

namespace BH.Core.Models.Groups
{
    // The one place in the project that converts a half-open FrameSpan into an inclusive interval.
    // NativeQuickIntervalTree matches on [From, To] with both ends included and offers no half-open
    // query, so a span has to hand it LastFrame - and it can, unconditionally, because FrameSpan
    // guarantees FrameDuration >= 1 and Interval's own constructor rejects From > To.
    //
    // Every caller passes whole spans for exactly this reason: keeping the conversion here is what
    // stops a bare -1 from appearing anywhere else.

    public struct IdsGroup : IDisposable
    {
        public NativeQuickIntervalTree<int, ObjectId> Frame2Id;
        public NativeHashMap<ObjectId, ObjectId> Id2ParentId;
        public NativeHashSet<ObjectId> InframeIds;

        public NativeQuickIntervalTree<int, AudioId> Audio2Id;

        public void AddDefault(ObjectId objectId, ObjectId parentObjectId, in FrameSpan span)
        {
            Frame2Id.Add(span.StartFrame, span.LastFrame, objectId);
            Id2ParentId[objectId] = parentObjectId;
        }

        // Frame2Id answers "which objects are alive on frame N", so an object that is alive on no
        // frame simply is not in it - there is no interval that matches nothing (FrameSpan cannot be
        // empty, and Interval rejects From > To). It still belongs in Id2ParentId: the hierarchy
        // exists whether or not anything of it plays, and its own children resolve through it.
        //
        // Because of this, Frame2Id is NOT the roster of what has been added - LevelStateBuilder
        // tears a level down off Instances.ObjectTypes instead, which holds every object either way.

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
            Frame2Id.Remove(objectId);
            Frame2Id.Add(span.StartFrame, span.LastFrame, objectId);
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

        // THE TEARDOWN PAIR, and it exists because Frame2Id answers a removal by SCANNING every
        // interval it holds. One removal is O(objects), so removing a whole level one object at a
        // time is O(objects^2) - measured at 4s for 8000 objects and rising with the square, i.e. a
        // level swap on a heavy level reads as a hang rather than as a wait. Nothing else about the
        // teardown is quadratic, so the tree is dropped in ONE call and the per-object loop keeps
        // only the parts that are already O(1).
        //
        // Splitting them is safe in exactly one direction: an INFRAME object never enters Frame2Id
        // (AddInframe writes Id2ParentId and InframeIds alone), so clearing the tree wholesale can
        // only ever reach level objects - while Id2ParentId holds both kinds and therefore still has
        // to be unlinked one id at a time.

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
            Audio2Id.Remove(audioId);
            Audio2Id.Add(span.StartFrame, span.LastFrame, audioId);
        }

        public void RemoveAudio(AudioId audioId)
        {
            Audio2Id.Remove(audioId);
        }

        public void ClearAudio()
        {
            Audio2Id.Clear();
        }

        // TODO optimize 2 both calls for each Add call, need some kind of "partially build"
        public void RebuildObjects()
        {
            Frame2Id.Build();
        }

        public void RebuildAudios()
        {
            Audio2Id.Build();
        }

        public IdsGroup(int instancesCapacity, int inframeCapacity, int audioCapacity)
        {
            var allCapacity = instancesCapacity + inframeCapacity;
            Frame2Id = new NativeQuickIntervalTree<int, ObjectId>(instancesCapacity, Allocator.Persistent);
            Id2ParentId = new NativeHashMap<ObjectId, ObjectId>(allCapacity, Allocator.Persistent);
            InframeIds = new NativeHashSet<ObjectId>(inframeCapacity, Allocator.Persistent);
            Audio2Id = new NativeQuickIntervalTree<int, AudioId>(audioCapacity, Allocator.Persistent);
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