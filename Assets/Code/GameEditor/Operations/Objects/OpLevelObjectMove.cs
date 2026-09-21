using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using Unity.Mathematics;

namespace BH.GameEditor.Operations.Objects
{
    // A MOVE CARRIES THE SUBTREE, and that is a translation rather than a fit. A child's Span is
    // authored in the same absolute frames its parent's is, so shifting only the parent leaves the
    // children where they were and FrameSpanFitMath.TryResolve then clips them - or drops them from
    // the level entirely, silently, which is what this used to do. Resyncing is not moving: it
    // re-reads what the descendants play as, it does not retime them.
    //
    // A MATERIALIZED CHILD IS NEVER WRITTEN TO. The copies under a PrefabObject are not authored
    // data at all - PrefabMaterializer recomputes them from the placement's own span on every
    // resync - so shifting them here would be double-moved on the way in and overwritten on the way
    // out. That is also why a placement already behaved the way this makes ordinary objects behave.
    //
    // ONLY THE FRAME DELTA CASCADES. Layer is parent-relative everywhere (LayerMath.GetGlobalLayer),
    // so a child follows a lane change without anything being written to it.

    /// <summary>
    /// Drag-to-move on LevelTimelineView: shifts the object's whole span (duration is invariant
    /// under a shift, which is the point of storing one) and its Layer atomically in one undo step.
    /// Unlike OpLevelObjectSpan/OpLevelObjectLayer (EditObjectOperation, one field each - dragging
    /// via those would need 2 separate undo presses to fully revert one drag gesture), this is a
    /// direct LevelEditorOperation so both fields move together. Delta clamping (frame/layer bounds)
    /// happens in the caller before Init, same convention as the single-field ops; the shifted span
    /// is stored as authored, and what its descendants play as is re-resolved into LevelState.
    /// </summary>
    public class OpLevelObjectMove : LevelEditorOperation, IObjectTargetedOperation, ICarryingOperation
    {
        public ObjectId ObjectId;
        public int DeltaFrame;
        public int DeltaLayer;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        // A CARRIED PLACEMENT IS A MOVED PLACEMENT, and the only thing that told LevelEditor so was
        // the target above - which names the object the author dragged and never the group's
        // contents. See ICarryingOperation.
        IReadOnlyList<ObjectId> ICarryingOperation.CarriedObjectIds => _carried;

        private FrameSpan _prevSpan;
        private int _prevLayer;

        // See EditObjectOperation's own doc comment on RecordModification - a drag that lands on a
        // materialized Prefab child needs the same per-instance override treatment as the equivalent
        // numeric-field edit (OpLevelObjectLayer). Only Layer participates here, not the span -
        // dragging a child horizontally in time isn't in scope for the override system.
        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
        private Modification _cachedModification;

        // The carried descendants and the spans they had before this drag. Undo restores by VALUE
        // rather than by shifting back: the caller's clamp is what keeps a shift lossless, and an
        // undo that trusts it would turn a clamped gesture into a permanent offset.
        private readonly List<ObjectId> _carried = new();
        private readonly List<FrameSpan> _carriedSpans = new();

        public override string OperationNameKey => "op_level_object_move";

        // The DELTAS plus where it ended up: a drag is a relative edit, so the two numbers the
        // author actually caused are the deltas, and the resulting span is what they can check.
        public override string Describe(Level level) => OperationDetails.Join(
            OperationDetails.Object(TargetScope ?? level?.Game, ObjectId),
            DeltaFrame == 0 ? null : (DeltaFrame > 0 ? "+" : "") + DeltaFrame + "f",
            DeltaLayer == 0 ? null : "layer " + (DeltaLayer > 0 ? "+" : "") + DeltaLayer,
            _carried.Count == 0 ? null : "+" + _carried.Count + " carried");

        public void Init(ObjectId objectId, int deltaFrame, int deltaLayer)
        {
            ObjectId = objectId;
            DeltaFrame = deltaFrame;
            DeltaLayer = deltaLayer;
        }

        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            DeltaFrame = 0;
            DeltaLayer = 0;
            _prevSpan = default;
            _prevLayer = 0;

            _modifiedPlacement = null;
            _modifiedKey = default;
            _cachedModification = null;

            _carried.Clear();
            _carriedSpans.Clear();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = scope.Objects[ObjectId];
            _prevSpan = obj.Span;
            _prevLayer = obj.Layer;

            // Shifted from the span the object had before this drag, never accumulated - and stored
            // as authored, with no fitting into the parent. Dragging a child past its parent's edge
            // hides the part that no longer fits instead of trimming it away, so dragging back brings
            // it back (see Core's FrameSpanFitMath header).
            obj.Span = _prevSpan.Shifted(DeltaFrame);
            obj.Layer = _prevLayer + DeltaLayer;

            // A moved object inside a Prefab template has no LevelState entry of its own to touch -
            // see KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            var syncsState = scope == level.Game;

            CollectCarried(scope, ObjectId, _carried);
            _carriedSpans.Clear();
            for (var i = 0; i < _carried.Count; i++)
            {
                var child = scope.Objects[_carried[i]];
                _carriedSpans.Add(child.Span);
                child.Span = child.Span.Shifted(DeltaFrame);

                // The authored half, per child: keyframes are stored local to the span they belong
                // to, so the cached RectInstance range has to travel with it or the animation slides
                // against its own object.
                if (syncsState)
                    SpanStateResync.SyncAuthored(ref levelState, child, child.Span, level.Settings.Fps);
            }

            if (syncsState) Apply(scope, ref levelState, obj.Span, obj.Layer, level.Settings.Fps);

            ModificationRecorder.Record(scope, ObjectId, ModificationFields.Layer, obj.Layer,
                out _modifiedPlacement, out _modifiedKey, out _cachedModification);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = scope.Objects[ObjectId];
            var syncsState = scope == level.Game;

            obj.Span = _prevSpan;
            obj.Layer = _prevLayer;

            for (var i = 0; i < _carried.Count; i++)
            {
                if (!scope.Objects.TryGetValue(_carried[i], out var child)) continue;

                child.Span = _carriedSpans[i];
                if (syncsState)
                    SpanStateResync.SyncAuthored(ref levelState, child, child.Span, level.Settings.Fps);
            }

            if (syncsState) Apply(scope, ref levelState, _prevSpan, _prevLayer, level.Settings.Fps);

            ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);
        }

        // Undo runs exactly this too: LevelState is a function of the model, so restoring the model
        // and re-resolving is the whole revert - there is nothing cached to put back.
        private void Apply(IObjectScope scope, ref LevelState levelState, in FrameSpan span, int layer,
            int framerate)
        {
            levelState.Instances.Layers[ObjectId] = layer;
            SpanStateResync.SyncAuthored(ref levelState, scope.Objects[ObjectId], span, framerate);
            SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }

        /// <summary> Every descendant a move of <paramref name="rootId"/> takes with it: the whole
        /// subtree minus the copies some placement materialized. </summary>
        public static void CollectCarried(IObjectScope scope, ObjectId rootId, List<ObjectId> buffer)
        {
            buffer.Clear();
            if (scope?.Objects == null) return;

            var subtree = FrameSpanFitMath.GetSubtreeTopDown(scope, rootId);
            if (subtree.Count == 0) return;

            // One pass over the placements rather than TryFindOwningPlacement per candidate, which
            // is the same scan repeated once per descendant.
            var materialized = new HashSet<ObjectId>();
            foreach (var obj in scope.Objects.Values)
            {
                if (obj is not PrefabObject placement) continue;
                foreach (var outerId in placement.ObjectIds.Values)
                    materialized.Add(outerId);
            }

            foreach (var id in subtree)
                if (!materialized.Contains(id))
                    buffer.Add(id);
        }

        // Clamped over the SUBTREE, not over the moved object alone. A child authored left of its
        // parent is what stops a leftward drag, because the carry is a translation: shrinking the
        // delta for the parent only would change the offsets the author built.

        /// <summary> How far a move may actually go, with everything it carries kept inside
        /// [<paramref name="minStartFrame"/>, <paramref name="maxEndFrame"/>]. Pass
        /// <see cref="int.MaxValue"/> for no upper bound - a level's own end is not one. </summary>
        public static int ClampDelta(IObjectScope scope, ObjectId rootId, int deltaFrame,
            int minStartFrame, int maxEndFrame)
        {
            if (scope?.Objects == null) return deltaFrame;
            if (!scope.Objects.TryGetValue(rootId, out var root)) return deltaFrame;

            var minStart = root.Span.StartFrame;
            var maxEnd = root.Span.EndFrame;

            var carried = new List<ObjectId>();
            CollectCarried(scope, rootId, carried);
            foreach (var id in carried)
            {
                var child = scope.Objects[id];
                minStart = math.min(minStart, child.Span.StartFrame);
                maxEnd = math.max(maxEnd, child.Span.EndFrame);
            }

            if (minStart + deltaFrame < minStartFrame) deltaFrame = minStartFrame - minStart;
            if (maxEndFrame != int.MaxValue && maxEnd + deltaFrame > maxEndFrame)
                deltaFrame = maxEndFrame - maxEnd;

            // A subtree already wider than the bounds allow has no legal shift at all, and the two
            // corrections above would then fight each other into an arbitrary one.
            if (minStart + deltaFrame < minStartFrame) return 0;
            return deltaFrame;
        }

        /// <summary> Whether some other dragged object already carries this one, in which case it
        /// must not get a move of its own - it would be shifted twice. </summary>
        public static bool IsCarried(IObjectScope scope, ObjectId objectId, IReadOnlyList<ObjectId> draggedIds)
        {
            for (var i = 0; i < draggedIds.Count; i++)
            {
                if (draggedIds[i] == objectId) continue;
                if (HierarchyMath.GetDistanceToAncestor(scope, objectId, draggedIds[i]) != 0) return true;
            }

            return false;
        }
    }
}