using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, PitchShifter group. </summary>
    public class OpLevelAudioTrackPitchShifter : AudioTrackFieldOperation<AudioPitchShifter>
    {
        public override string OperationNameKey => "op_level_audio_track_pitch_shifter";

        private AudioPitchShifter _previous;

        public override bool ActiveLevel => true;
        protected override AudioPitchShifter GetValue(LevelTrack track)
        {
            _previous = track.Effects.PitchShifter;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioPitchShifter value) => track.Effects.PitchShifter = value;

        public override bool ActiveState => true;
        protected override AudioPitchShifter GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioPitchShifter value)
            => levelState.Audio.PitchShifterEffects[AudioId] = new AudioPitchShifterState(value);
    }
}
