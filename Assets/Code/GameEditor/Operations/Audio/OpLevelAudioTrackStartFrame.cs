using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Single-field Start edit (Inspector text field) - distinct from OpLevelAudioTrackMove
    /// (drag gesture, shifts both bounds preserving duration). Audio2Id stores [start,end] as one
    /// interval keyed by AudioId, so editing one bound needs the other (unchanged) bound cached to
    /// remove+re-add it - mirrors OpLevelObjectStartFrame exactly, just for LevelTrack/AudioId.
    /// </summary>
    public class OpLevelAudioTrackStartFrame : AudioTrackFieldOperation<int>
    {
        public override string OperationNameKey => "op_level_audio_track_start_frame";

        private int _pairedEndFrame;
        private int _previousStart;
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
            _pairedEndFrame = track.EndFrame;
            _previousStart = track.StartFrame;
            return _previousStart;
        }
        protected override void SetValue(LevelTrack track, int value) => track.StartFrame = value;

        public override bool ActiveState => true;
        protected override int GetValue(ref LevelState levelState) => _previousStart;
        protected override void SetValue(ref LevelState levelState, int value)
        {
            levelState.Ids.Audio2Id.Remove(AudioId);
            levelState.Ids.Audio2Id.Add(value, _pairedEndFrame, AudioId);
            levelState.Audio.SetFrameRange(AudioId, value, _pairedEndFrame, _framerate);
        }
    }
}
