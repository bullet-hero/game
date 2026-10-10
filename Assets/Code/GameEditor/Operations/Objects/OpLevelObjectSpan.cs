using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Objects
{
    // Stored as authored, exactly as typed, NOT fitted into the parent: an overhang is legal and never plays.
    // The whole subtree is re-resolved into LevelState inside this operation, so one edit stays one undo
    // step.

    // A placement's LENGTH is an override: ApplyRoot copies the template's duration on every materialize/load
    // and ApplyModifications runs after it, so a (PrefabRoot, PlacementDuration) Modification makes it stick.
    // Only the DURATION is recorded (start, anchors, layer are its own).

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