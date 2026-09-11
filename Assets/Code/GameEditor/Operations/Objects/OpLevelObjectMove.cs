using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    /// <summary>
    /// Drag-to-move on LevelTimelineView: shifts the object's whole span (duration is invariant
    /// under a shift, which is the point of storing one) and its Layer atomically in one undo step.
    /// Unlike OpLevelObjectSpan/OpLevelObjectLayer (EditObjectOperation, one field each - dragging
    /// via those would need 2 separate undo presses to fully revert one drag gesture), this is a
    /// direct LevelEditorOperation so both fields move together. Delta clamping (frame/layer bounds)
    /// happens in the caller before Init, same convention as the single-field ops; the shifted span
    /// is stored as authored, and what its descendants play as is re-resolved into LevelState.
    /// </summary>
    public class OpLevelObjectMove : LevelEditorOperation, IObjectTargetedOperation
    {
        public ObjectId ObjectId;
        public int DeltaFrame;
        public int DeltaLayer;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private FrameSpan _prevSpan;
        private int _prevLayer;

        // See EditObjectOperation's own doc comment on RecordModification - a drag that lands on a
        // materialized Prefab child needs the same per-instance override treatment as the equivalent
        // numeric-field edit (OpLevelObjectLayer). Only Layer participates here, not the span -
        // dragging a child horizontally in time isn't in scope for the override system.
        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
        private Modification _cachedModification;

        public override string OperationNameKey => "op_level_object_move";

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

            if (syncsState) Apply(scope, ref levelState, _prevSpan, _prevLayer, level.Settings.Fps);

            ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);
        }

        // Undo runs exactly this too: LevelState is a function of the model, so restoring the model
        // and re-resolving is the whole revert - there is nothing cached to put back.
        private void Apply(IObjectScope scope, ref LevelState levelState, in FrameSpan span, int layer,
            int framerate)
        {
            levelState.Instances.Layers[ObjectId] = layer;
            SpanStateResync.SyncAuthored(ref levelState, ObjectId, span, framerate);
            SpanStateResync.Resync(scope, ObjectId, ref levelState);
        }
    }
}
