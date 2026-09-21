using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Shared.Collections;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of LevelKeyframeValueOperation&lt;,&gt; - lets callers (InspectorEventKeyXxxView
    /// track views) Init whichever concrete OpXxxValue a level-global track maps to without needing
    /// its exact closed generic type, only its System.Type (for OperationPool.Get(Type)) and this
    /// interface. Mirrors IKeyframeValueOperation/IAudioKeyframeValueOperation's role for the
    /// RectObject/Audio hierarchies.
    /// </summary>
    public interface ILevelKeyframeValueOperation
    {
        void Init(int frame, IFrame newKeyframe);
    }

    /// <summary>
    /// Level-global counterpart of KeyframeValueOperation&lt;TObject,TKeyframe,TKeyState&gt;/
    /// AudioKeyframeValueOperation&lt;TKeyframe,TKeyState&gt; - in-place edit of an EXISTING
    /// keyframe's payload and/or Ease (Frame never changes here - that's LevelKeyframeOperation's
    /// Move), for a track with NO owning id at all (one List&lt;TKeyframe&gt; for the whole level -
    /// see LevelKeyframeOperation's own doc comment for the full track list).
    ///
    /// Constrained to IFrame (not IKeyframe), same reasoning as LevelKeyframeOperation - Checkpoint
    /// (GameEvents.Checkpoints) and BoolKey (PlayerEvents.Visibles/Controls/Collisions) have no
    /// Ease at all, but still need their non-Frame fields edited in place here.
    ///
    /// The runtime mirror is a NativeSortedList&lt;int,TKeyState&gt; keyed DIRECTLY by frame (see
    /// LevelKeyframeOperation's own doc comment) - so the state write is a plain positional
    /// SetValueAtIndex(index, value), unlike KeyframeValueOperation/AudioKeyframeValueOperation's
    /// owner-keyed NativeListedHashMap.SetElement(id, index, value).
    /// </summary>
    public abstract class LevelKeyframeValueOperation<TKeyframe, TKeyState> : LevelEditorOperation, ILevelKeyframeValueOperation
        where TKeyframe : class, IFrame, ICopyable<TKeyframe>, new()
        where TKeyState : unmanaged, IKeyframeState
    {
        /// <summary> Identifies which existing keyframe to edit - unchanged by this operation. </summary>
        public int Frame;
        /// <summary> Fully-formed replacement keyframe (same Frame, edited payload and/or Ease). </summary>
        public TKeyframe NewKeyframe;

        // Re-cached every Redo, right before the overwrite - safe because Undo always restores
        // it first, same reasoning KeyframeValueOperation/AudioKeyframeValueOperation already rely on.
        private TKeyframe _previousKeyframe;

        public void Init(int frame, TKeyframe newKeyframe)
        {
            Frame = frame;
            NewKeyframe = newKeyframe;
        }
        void ILevelKeyframeValueOperation.Init(int frame, IFrame newKeyframe) => Init(frame, (TKeyframe)newKeyframe);
        public override void Reset()
        {
            Frame = FrameRules.NoFrame;
            NewKeyframe = null;
            _previousKeyframe = null;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override string Describe(Level level) => OperationDetails.Frame(Frame);

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(NewKeyframe, level, ref levelState);
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(_previousKeyframe, level, ref levelState);

        private void Apply(TKeyframe keyframe, Level level, ref LevelState levelState)
        {
            var list = GetKeyframes(level);
            var index = FindIndexByFrame(list, Frame);

            _previousKeyframe = list[index];
            list[index] = keyframe;
            GetGroup(ref levelState).SetValueAtIndex(index, ToState(keyframe, level.Settings.Fps));
            SyncManaged(Frame, keyframe, ref levelState);
        }

        /// <summary> For a track whose payload does not fit in its unmanaged TKeyState and lives in a
        /// managed group beside it (today: ColorCurves' eight curves). Called with the keyframe that
        /// just landed on the frame, on Redo and Undo alike. </summary>
        protected virtual void SyncManaged(int frame, TKeyframe keyframe, ref LevelState levelState)
        {
        }

        // Identical shape to KeyframeValueOperation/AudioKeyframeValueOperation's own copies.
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

        protected abstract List<TKeyframe> GetKeyframes(Level level);
        protected abstract NativeSortedList<int, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
    }
}
