using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Chorus group. </summary>
    public class OpLevelAudioTrackChorus : AudioTrackFieldOperation<AudioChorus>
    {
        public override string OperationNameKey => "op_level_audio_track_chorus";

        private AudioChorus _previous;

        public override bool ActiveLevel => true;
        protected override AudioChorus GetValue(LevelTrack track)
        {
            _previous = track.Effects.Chorus;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioChorus value) => track.Effects.Chorus = value;

        public override bool ActiveState => true;
        protected override AudioChorus GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioChorus value)
            => levelState.Audio.ChorusEffects[AudioId] = new AudioChorusState(value);
    }
}
