using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Flange group. </summary>
    public class OpLevelAudioTrackFlange : AudioTrackFieldOperation<AudioFlange>
    {
        public override string OperationNameKey => "op_level_audio_track_flange";

        private AudioFlange _previous;

        public override bool ActiveLevel => true;
        protected override AudioFlange GetValue(LevelTrack track)
        {
            _previous = track.Effects.Flange;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioFlange value) => track.Effects.Flange = value;

        public override bool ActiveState => true;
        protected override AudioFlange GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioFlange value)
            => levelState.Audio.FlangeEffects[AudioId] = new AudioFlangeState(value);
    }
}
