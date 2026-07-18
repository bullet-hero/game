using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> End counterpart of OpLevelAudioTrackStartFrame - see its doc comment. </summary>
    public class OpLevelAudioTrackEndFrame : AudioTrackFieldOperation<int>
    {
        public override string OperationNameKey => "op_level_audio_track_end_frame";

        private int _pairedStartFrame;
        private int _previousEnd;
        private int _framerate;

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Redo(level, meta, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Undo(level, meta, ref levelState);
        }

        public override bool ActiveLevel => true;
        protected override int GetValue(LevelTrack track)
        {
            _pairedStartFrame = track.StartFrame;
            _previousEnd = track.EndFrame;
            return _previousEnd;
        }
        protected override void SetValue(LevelTrack track, int value) => track.EndFrame = value;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState) => _previousEnd;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            levelState.Ids.Audio2Id.Remove(AudioId);
            levelState.Ids.Audio2Id.Add(_pairedStartFrame, value, AudioId);
            levelState.Audio.SetFrameRange(AudioId, _pairedStartFrame, value, _framerate);
        }
    }
}
