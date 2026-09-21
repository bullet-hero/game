using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Replaces the old OpLevelObjectStartFrame/OpLevelObjectEndFrame pair. Those existed only
    // because the lifetime was two fields, and each of them had to carry the other one around
    // (_pairedEndFrame/_pairedStartFrame) just to re-insert one interval into Frame2Id - which also
    // meant dragging both edges of an object took two undo presses to revert.
    //
    // The written value is stored as authored, exactly as typed. It is NOT fitted into the parent:
    // an overhanging span is legal authored data whose overhanging part simply never plays, and
    // trimming it here is what used to destroy the author's own number the moment a parent shrank
    // (see Core's FrameSpanFitMath header). What the edit does have to do is re-resolve the whole
    // subtree into LevelState, inside this same operation, so one edit stays one undo step.

    // A PREFAB PLACEMENT'S LENGTH IS AN OVERRIDE, and that is what this operation records for one
    // rather than refusing it (which is what it used to do). A placement is its template's root
    // materialized, length included: PrefabRootUtils.ApplyRoot copies Prefab.Root.Span's duration
    // onto it on every materialize and every load, so a duration written here alone would be undone
    // by the very next resync. ApplyModifications runs AFTER ApplyRoot in both consumers, so a
    // Modification keyed (PrefabRoot, PlacementDuration) is what makes the written length stick -
    // and it is also what makes "revert to the template's length" an ordinary override removal.
    //
    // ONLY THE DURATION IS RECORDED, never the whole span. The start, the anchors and the layer
    // stay the placement's own authored fields, and an override restating one of them would beat
    // the next ordinary move of the placement, since ApplyModifications runs last. A move therefore
    // records nothing at all - the comparison in SetValue is what decides that, per application,
    // so Undo judges by the same number Redo did.

    /// <summary> Sets an object's whole authored lifetime at once, re-resolving what it and its
    /// descendants play as. </summary>
    public class OpLevelObjectSpan : EditObjectOperation<FrameSpan, RectObject>
    {
        public override string OperationNameKey => "op_level_object_span";

        // EditObjectOperation.SetValue(ref LevelState, value) has no access to Level, so the
        // framerate (for the cached RectInstance times) and the scope itself are captured on the way
        // in.
        private int _framerate;
        private IObjectScope _scope;

        // The state half runs after the model half and restores by value, so it needs the span the
        // object had BEFORE this operation wrote to it - captured while the model half still can.
        private FrameSpan _previous;

        // Whether THIS application changed a placement's length, decided in SetValue and read by
        // ModificationField/ModificationValue immediately afterwards (RecordModification runs after
        // SetValue on every Redo). A plain object, or a placement merely moved, records nothing.
        private bool _recordDuration;

        public override void Reset()
        {
            base.Reset();
            _framerate = 0;
            _scope = null;
            _previous = default;
            _recordDuration = false;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            Capture(level);
            base.Redo(level, meta, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            Capture(level);
            base.Undo(level, meta, ref levelState);
        }

        private void Capture(Level level)
        {
            _scope = TargetScope ?? level.Game;
            _framerate = level.Settings.Fps;
        }

        public override bool ActiveLevel => true;

        protected override FrameSpan GetValue(RectObject obj)
        {
            _previous = obj.Span;
            return _previous;
        }

        protected override void SetValue(RectObject obj, FrameSpan value)
        {
            // Compared against the length the object HAS rather than one cached on the way in, so
            // Undo judges by the same number Redo did.
            _recordDuration = obj is PrefabObject && value.FrameDuration != obj.Span.FrameDuration;

            obj.Span = value;
        }

        protected override int ModificationField
            => _recordDuration ? ModificationFields.PlacementDuration : ModificationFields.Span;

        protected override object ModificationValue
            => _recordDuration ? Value.FrameDuration : (object)Value;

        public override bool ActiveState => true;
        protected override FrameSpan GetValue(ref LevelState levelState) => _previous;

        protected override void SetValue(ref LevelState levelState, FrameSpan value)
        {
            // The OBJECT, not its id: a placement's instance origin is not its span start, and the
            // span passed here is the one being written rather than the one the model holds - see
            // SpanStateResync.SyncAuthored.
            if (_scope.Objects.TryGetValue(ObjectId, out var obj))
                SpanStateResync.SyncAuthored(ref levelState, obj, value, _framerate);
            SpanStateResync.Resync(_scope, ObjectId, ref levelState);
        }
    }
}