using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of AudioKeyframeValueOperation&lt;,&gt; - mirrors IKeyframeValueOperation's
    /// role for the RectObject/ObjectId hierarchy.
    /// </summary>
    public interface IAudioKeyframeValueOperation
    {
        void Init(AudioId audioId, int frame, IKeyframe newKeyframe);
    }

    /// <summary>
    /// LevelTrack (audio) counterpart of KeyframeValueOperation: in-place edit of an existing keyframe's
    /// payload/Ease (Frame never changes here: that is AudioKeyframeOperation's Move).
    /// </summary>
    public abstract class AudioKeyframeValueOperation<TKeyframe, TKeyState> : LevelEditorOperation, IAudioKeyframeValueOperation
        where TKeyframe : class, IKeyframe
        where TKeyState : unmanaged, IKeyframeState
    {
        public AudioId AudioId;
        /// <summary> Identifies which existing keyframe to edit - unchanged by this operation. </summary>
        public int Frame;
        /// <summary> Fully-formed replacement keyframe (same Frame, edited payload and/or Ease). </summary>
        public TKeyframe NewKeyframe;

        private TKeyframe _previousKeyframe;

        // Redo found no keyframe on Frame: nothing written, nothing cached, Undo mirrors the no-op.
        private bool _refused;

        public override bool WasRefused => _refused;

        public void Init(AudioId audioId, int frame, TKeyframe newKeyframe)
        {
            AudioId = audioId;
            Frame = frame;
            NewKeyframe = newKeyframe;
        }
        void IAudioKeyframeValueOperation.Init(AudioId audioId, int frame, IKeyframe newKeyframe)
            => Init(audioId, frame, (TKeyframe)newKeyframe);
        public override void Reset()
        {
            AudioId = AudioId.Null;
            Frame = FrameRules.NoFrame;
            NewKeyframe = null;
            _previousKeyframe = null;
            _refused = false;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override string Describe(Level level) => OperationDetails.Join(
            "audio #" + AudioId.value, OperationDetails.Frame(Frame));

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _refused = !TryApply(NewKeyframe, level, ref levelState);
            if (_refused)
                BHLogger.LogWarning(
                    $"{OperationNameKey} refused: audio {AudioId.value} has no keyframe on frame {Frame}");
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_refused) TryApply(_previousKeyframe, level, ref levelState);
        }

        private bool TryApply(TKeyframe keyframe, Level level, ref LevelState levelState)
        {
            var track = level.Audio.Tracks[AudioId];
            var list = GetKeyframes(track);
            var index = FindIndexByFrame(list, Frame);
            if (index < 0) return false;

            _previousKeyframe = list[index];
            list[index] = keyframe;
            GetGroup(ref levelState).SetElement(AudioId, index, ToState(keyframe, level.Settings.Fps));
            return true;
        }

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

        protected abstract List<TKeyframe> GetKeyframes(LevelTrack track);
        protected abstract NativeListedHashMap<AudioId, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
    }
}
