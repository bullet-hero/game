using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;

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
    /// LevelTrack (audio) counterpart of KeyframeValueOperation&lt;TObject, TKeyframe, TKeyState&gt;
    /// - in-place edit of an EXISTING keyframe's payload/Ease (Frame never changes here - that's
    /// AudioKeyframeOperation&lt;,&gt;'s Move). See that base type's own doc comment for why this
    /// is a separate hierarchy from the structural Add/Remove/Move one.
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
            Frame = 0;
            NewKeyframe = null;
            _previousKeyframe = null;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(NewKeyframe, level, ref levelState);
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(_previousKeyframe, level, ref levelState);

        private void Apply(TKeyframe keyframe, Level level, ref LevelState levelState)
        {
            var track = FindTrack(level, AudioId);
            var list = GetKeyframes(track);
            var index = FindIndexByFrame(list, Frame);

            _previousKeyframe = list[index];
            list[index] = keyframe;
            GetGroup(ref levelState).SetElement(AudioId, index, ToState(keyframe, level.Settings.Framerate));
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

        private static LevelTrack FindTrack(Level level, AudioId audioId)
        {
            var tracks = level.Audio.Tracks;
            for (var i = 0; i < tracks.Count; i++)
                if (tracks[i].AudioId == audioId)
                    return tracks[i];
            return null;
        }

        protected abstract List<TKeyframe> GetKeyframes(LevelTrack track);
        protected abstract NativeListedHashMap<AudioId, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
    }
}
