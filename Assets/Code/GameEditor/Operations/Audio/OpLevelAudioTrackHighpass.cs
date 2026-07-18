using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Highpass group. </summary>
    public class OpLevelAudioTrackHighpass : AudioTrackFieldOperation<AudioHighpass>
    {
        public override string OperationNameKey => "op_level_audio_track_highpass";

        private AudioHighpass _previous;

        public override bool ActiveLevel => true;
        protected override AudioHighpass GetValue(LevelTrack track)
        {
            _previous = track.Effects.Highpass;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioHighpass value) => track.Effects.Highpass = value;

        public override bool ActiveState => true;
        protected override AudioHighpass GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioHighpass value)
            => levelState.Audio.HighpassEffects[AudioId] = new AudioHighpassState(value);
    }
}
