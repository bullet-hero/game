using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of LevelKeyframeValueOperation&lt;,&gt; for callers holding only a System.Type
    /// (InspectorEventKeyXxxView). Mirrors IKeyframeValueOperation for the level-global tracks.
    /// </summary>
    public interface ILevelKeyframeValueOperation
    {
        void Init(int frame, IFrame newKeyframe);
    }

    /// <summary>
    /// Level-global counterpart of KeyframeValueOperation: in-place edit of an existing keyframe. The state
    /// write is positional (SetValueAtIndex into a frame-keyed NativeSortedList), not owner-keyed SetElement.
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

        // Redo found no keyframe on Frame: nothing written, nothing cached, Undo mirrors the no-op.
        private bool _refused;

        public override bool WasRefused => _refused;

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
            _refused = false;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override string Describe(Level level) => OperationDetails.Frame(Frame);

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _refused = !TryApply(NewKeyframe, level, ref levelState);
            if (_refused)
                BHLogger.LogWarning($"{OperationNameKey} refused: the track has no keyframe on frame {Frame}");
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_refused) TryApply(_previousKeyframe, level, ref levelState);
        }

        private bool TryApply(TKeyframe keyframe, Level level, ref LevelState levelState)
        {
            var list = GetKeyframes(level);
            var index = FindIndexByFrame(list, Frame);
            if (index < 0) return false;

            _previousKeyframe = list[index];
            list[index] = keyframe;
            GetGroup(ref levelState).SetValueAtIndex(index, ToState(keyframe, level.Settings.Fps));
            SyncManaged(Frame, keyframe, ref levelState);
            return true;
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
