using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of KeyframeValueOperation&lt;,,&gt; for callers holding only a System.Type
    /// (InspectorKeyXxxView). IKeyframeOperation's counterpart for in-place edits.
    /// </summary>
    public interface IKeyframeValueOperation
    {
        void Init(ObjectId objectId, int frame, IKeyframe newKeyframe);
    }

    /// <summary>
    /// In-place edit of an EXISTING keyframe's payload/Ease (Frame never changes: that is KeyframeOperation's
    /// Move). Its own hierarchy so structural and value edits do not tangle, despite the duplicated search.
    /// </summary>
    public abstract class KeyframeValueOperation<TObject, TKeyframe, TKeyState> : LevelEditorOperation, IKeyframeValueOperation
        where TObject : RectObject
        where TKeyframe : class, IKeyframe, ICopyable<TKeyframe>
        where TKeyState : unmanaged, IKeyframeState
    {
        public ObjectId ObjectId;
        /// <summary> Identifies which existing keyframe to edit - unchanged by this operation. </summary>
        public int Frame;
        /// <summary> Fully-formed replacement keyframe (same Frame, edited payload and/or Ease). </summary>
        public TKeyframe NewKeyframe;

        // Re-cached every Redo, right before the overwrite - safe because Undo always restores
        // it first, same reasoning EditObjectOperation's OperationValueCached already relies on.
        private TKeyframe _previousKeyframe;

        // Redo found no keyframe on Frame: nothing written, nothing cached, Undo mirrors the no-op.
        private bool _refused;

        public override bool WasRefused => _refused;

        // See KeyframeOperation's own doc comment on ModificationField - same whole-track-override
        // machinery, just triggered from an in-place value edit instead of Add/Remove/Move.
        protected virtual int ModificationField => ModificationFields.None;

        // See KeyframeOperation's own doc comment on ResyncsShaderVerdict - same opt-in, same
        // scope gate, triggered from an in-place value edit instead of Add/Remove/Move.
        protected virtual bool ResyncsShaderVerdict => false;

        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
        private Modification _cachedModification;

        public void Init(ObjectId objectId, int frame, TKeyframe newKeyframe)
        {
            ObjectId = objectId;
            Frame = frame;
            NewKeyframe = newKeyframe;
        }
        void IKeyframeValueOperation.Init(ObjectId objectId, int frame, IKeyframe newKeyframe)
            => Init(objectId, frame, (TKeyframe)newKeyframe);
        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            Frame = FrameRules.NoFrame;
            NewKeyframe = null;
            _previousKeyframe = null;
            _refused = false;

            _modifiedPlacement = null;
            _modifiedKey = default;
            _cachedModification = null;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override string Describe(Level level) => OperationDetails.Join(
            OperationDetails.Object(TargetScope ?? level?.Game, ObjectId),
            OperationDetails.Field(ModificationField),
            OperationDetails.Frame(Frame));

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _refused = !TryApply(NewKeyframe, level, ref levelState, out var obj);
            if (_refused)
            {
                BHLogger.LogWarning(
                    $"{OperationNameKey} refused: object {ObjectId.value} has no keyframe on frame {Frame}");
                return;
            }

            RecordModification(level, obj);
            ResyncShaderVerdict(level, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (_refused) return;

            TryApply(_previousKeyframe, level, ref levelState, out _);
            RevertModification();
            ResyncShaderVerdict(level, ref levelState);
        }

        private void ResyncShaderVerdict(Level level, ref LevelState levelState)
        {
            if (!ResyncsShaderVerdict) return;
            if ((TargetScope ?? level.Game) != level.Game) return;
            ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }

        private bool TryApply(TKeyframe keyframe, Level level, ref LevelState levelState, out TObject obj)
        {
            var scope = TargetScope ?? level.Game;
            obj = (TObject)scope.GetObject(ObjectId);
            var list = GetKeyframes(obj);
            var index = FindIndexByFrame(list, Frame);
            if (index < 0) return false;

            _previousKeyframe = list[index];
            list[index] = keyframe;
            // A keyframe edit inside a Prefab template has no LevelState entry of its own to touch -
            // see KeyframeOperation's matching comment; the change reaches the canvas via
            // PrefabMaterializer.Resync instead (see EditorExtensions).
            if (scope == level.Game)
                GetGroup(ref levelState).SetElement(ObjectId, index, ToState(keyframe, level.Settings.Fps));
            return true;
        }

        // Whole-track override, same reasoning as KeyframeOperation.RecordModification.
        private void RecordModification(Level level, TObject obj)
        {
            if (ModificationField == ModificationFields.None)
            {
                _modifiedPlacement = null;
                return;
            }
            ModificationRecorder.Record(TargetScope ?? level.Game, ObjectId, ModificationField, GetKeyframes(obj).CopyList(),
                out _modifiedPlacement, out _modifiedKey, out _cachedModification);
        }
        private void RevertModification() => ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);

        private static int FindIndexByFrame(List<TKeyframe> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }

        protected abstract List<TKeyframe> GetKeyframes(TObject obj);
        protected abstract NativeListedHashMap<ObjectId, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
    }
}
