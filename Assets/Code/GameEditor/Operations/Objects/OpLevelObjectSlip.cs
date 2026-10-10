using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Generators.Modifiers;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Objects
{
    // The Edges tool's slip: the span stays, the CONTENT moves inside it. One operation, not a group of
    // Moves: InitMove refuses a move onto an occupied frame, which a +3 shift hits at once. One shared delta
    // is injective, so frames are written directly. Clamped HERE; Undo replays the clamped value.

    /// <summary> Shifts every keyframe of an object inside its own unchanged span. </summary>
    public class OpLevelObjectSlip : LevelEditorOperation, IObjectTargetedOperation
    {
        public ObjectId ObjectId;
        public int DeltaFrame;

        ObjectId IObjectTargetedOperation.TargetObjectId => ObjectId;

        private int _appliedDelta;

        public override string OperationNameKey => "op_level_object_slip";

        // Every early return leaves the delta at zero, the prefab refusals and a clamp to nothing alike.
        public override bool WasRefused => _appliedDelta == 0;

        public void Init(ObjectId objectId, int deltaFrame)
        {
            ObjectId = objectId;
            DeltaFrame = deltaFrame;
        }

        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            DeltaFrame = 0;
            _appliedDelta = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            if (!scope.Objects.TryGetValue(ObjectId, out var obj)) return;

            // A materialized prefab child is rebuilt on Resync and overrides are recorded per FIELD (a slip
            // touches up to eleven tracks): refused, slip prefab content in Prefab Mode. Fully qualified: the
            // PrefabMaterializer property shadows the type (CS0176).
            if (BH.Core.Services.PrefabMaterializer.TryFindOwningPlacement(scope, ObjectId, out _))
            {
                BHLogger.LogWarning("Cannot slip a materialized prefab child - edit its template instead.");
                _appliedDelta = 0;
                return;
            }

            // A placement has its own slip, OpLevelObjectPlacementOffset: its tracks are template copies that
            // ApplyRoot overwrites.
            if (obj is PrefabObject)
            {
                BHLogger.LogWarning("Cannot slip a prefab placement here - its in-point is what moves "
                                    + "its content (OpLevelObjectPlacementOffset).");
                _appliedDelta = 0;
                return;
            }

            _appliedDelta = ClampDelta(obj, DeltaFrame);
            if (_appliedDelta == 0) return;

            Shift(obj, _appliedDelta);
            Sync(level, scope, obj, ref levelState);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_appliedDelta == 0) return;

            var scope = TargetScope ?? level.Game;
            if (!scope.Objects.TryGetValue(ObjectId, out var obj)) return;

            Shift(obj, -_appliedDelta);
            Sync(level, scope, obj, ref levelState);
        }

        private void Sync(Level level, IObjectScope scope, RectObject obj, ref LevelState levelState)
        {
            // Rebuilding the object's whole LevelState entry rather than patching eleven native
            // keyframe slices in place: the slices are what LevelStateBuilder already knows how to
            // write, and a slip touches every one of them anyway.
            if (scope != level.Game) return; // a Prefab template has no LevelState entry of its own

            StateBuilder.RemoveObject(ObjectId, ref levelState);
            StateBuilder.AddObject(obj, scope, ref levelState, level.Settings.Fps);
        }

        /// <summary> How far the content may actually move: a keyframe may never leave the span it
        /// is stored local to. A track with no keyframes constrains nothing (an empty collection is
        /// valid data - the object simply uses BH.Shared.defaults for that field). </summary>
        public static int ClampDelta(RectObject obj, int deltaFrame)
        {
            if (deltaFrame == 0) return 0;

            var min = int.MaxValue;
            var max = int.MinValue;
            foreach (var track in ObjectTracks.Of(obj, ObjectTrackMask.All))
            {
                for (var i = 0; i < track.Count; i++)
                {
                    var frame = track.FrameAt(i);
                    if (frame < min) min = frame;
                    if (frame > max) max = frame;
                }
            }

            if (min > max) return 0; // nothing keyframed - a slip would move nothing

            var lowest = FrameRules.MinFrame - min;
            var highest = FrameRules.LastFrameOf(obj.Span.FrameDuration) - max;
            if (highest < lowest) return 0; // the span already holds less than its content

            return deltaFrame < lowest ? lowest : deltaFrame > highest ? highest : deltaFrame;
        }

        private static void Shift(RectObject obj, int deltaFrame)
        {
            foreach (var track in ObjectTracks.Of(obj, ObjectTrackMask.All))
                for (var i = 0; i < track.Count; i++)
                    track.SetFrameAt(i, track.FrameAt(i) + deltaFrame);
        }
    }
}