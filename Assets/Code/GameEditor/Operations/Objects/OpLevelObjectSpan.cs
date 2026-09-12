using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Logging;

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

    // A PREFAB PLACEMENT'S LENGTH IS NOT WRITTEN HERE, and the refusal lives in the operation
    // rather than only in the views because a shortcut and the command palette reach this without
    // one. A placement is its template's root materialized, length included:
    // PrefabRootUtils.ApplyRoot copies Prefab.Root.Span's duration onto it on every materialize and
    // every load, so a duration written here would be undone by the very next resync - in the undo
    // stack, on screen for a moment, then gone. The START is still the placement's own, which is
    // why this pins one half instead of refusing the whole edit: moving a placement is ordinary.

    /// <summary> Sets an object's whole authored lifetime at once, re-resolving what it and its
    /// descendants play as. </summary>
    public class OpLevelObjectSpan : EditObjectOperation<FrameSpan, RectObject>
    {
        public override string OperationNameKey => "op_level_object_span";

        /// <summary> Why a placement's length will not be written - said here so the gesture that
        /// declines to build this operation at all says the same thing. </summary>
        public const string PlacementLengthRefusal =
            "A prefab placement takes its length from its template - edit the template's own length instead.";

        // EditObjectOperation.SetValue(ref LevelState, value) has no access to Level, so the
        // framerate (for the cached RectInstance times) and the scope itself are captured on the way
        // in.
        private int _framerate;
        private IObjectScope _scope;

        // The state half runs after the model half and restores by value, so it needs the span the
        // object had BEFORE this operation wrote to it - captured while the model half still can.
        private FrameSpan _previous;

        public override void Reset()
        {
            base.Reset();
            _framerate = 0;
            _scope = null;
            _previous = default;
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
            // Undo judges by the same number Redo did. A MOVE still goes through - only the length
            // half is refused, and the inspector's Start field writes a whole span to move by.
            if (obj is PrefabObject && value.FrameDuration != obj.Span.FrameDuration)
            {
                BHLogger.LogError($"{PlacementLengthRefusal} (id={obj.ObjectId.value})");
                return;
            }

            obj.Span = value;
        }
        protected override int ModificationField => ModificationFields.Span;

        public override bool ActiveState => true;
        protected override FrameSpan GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, FrameSpan value)
        {
            SpanStateResync.SyncAuthored(ref levelState, ObjectId, value, _framerate);
            SpanStateResync.Resync(_scope, ObjectId, ref levelState);
        }
    }
}
