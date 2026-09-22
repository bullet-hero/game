using System;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using Unity.Collections;
using BH.Core.Utils;

namespace BH.Core.Models.Groups
{
    // The one place in the project that converts a half-open FrameSpan into an inclusive interval.
    // NativeIntervalIndex matches on [From, To] with both ends included and offers no half-open
    // query, so a span has to hand it LastFrame - and it can, unconditionally, because FrameSpan
    // guarantees FrameDuration >= 1.
    //
    // Every caller passes whole spans for exactly this reason: keeping the conversion here is what
    // stops a bare -1 from appearing anywhere else.
    //
    // THE SPAN INDEX IS NativeIntervalIndex NOW, and the swap is what made an edit affordable. What
    // it replaced was a centered interval tree built by recursive median partitioning: every write
    // marked it dirty and the next query rebuilt ALL of it - measured at ~28 ms on 20 000 intervals
    // against ~0.006 ms for the query itself, while the timeline commits an operation per DRAGGED
    // FRAME. Read NativeIntervalIndex's own header for what replaced it and why the obvious simpler
    // structure would not have done. Nothing about the answers changed: both ends still inclusive,
    // and the order of results is still nobody's promise.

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

        // THE TEARDOWN PAIR, and it exists because Frame2Id used to answer a removal by SCANNING
        // every interval it holds. One removal was O(objects), so removing a whole level one object
        // at a time was O(objects^2) - measured at 4s for 8000 objects and rising with the square,
        // i.e. a level swap on a heavy level read as a hang rather than as a wait.
        //
        // NativeIntervalIndex finds a removal by binary search instead, so the quadratic term is
        // gone - but the pair stays, because dropping every span in one call is still strictly less
        // work than n removals that each shift the array behind them.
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

        // THE "PARTIAL BUILD" THIS USED TO ASK FOR IS THE INDEX'S OWN TWO WRITE MODES NOW. Add
        // appends and leaves the array unsorted, so loading a level is n appends and ONE sort here;
        // Update and Remove work in place and need no rebuild at all, which is what an editor drag
        // takes. A query builds first if anything is still pending, so forgetting this call is slow
        // rather than wrong.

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