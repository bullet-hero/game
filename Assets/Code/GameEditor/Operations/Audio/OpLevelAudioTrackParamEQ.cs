using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, ParamEQ group. </summary>
    public class OpLevelAudioTrackParamEQ : AudioTrackFieldOperation<AudioParamEQ>
    {
        public override string OperationNameKey => "op_level_audio_track_param_eq";

        private AudioParamEQ _previous;

        public override bool ActiveLevel => true;
        protected override AudioParamEQ GetValue(LevelTrack track)
        {
            _previous = track.Effects.ParamEQ;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioParamEQ value) => track.Effects.ParamEQ = value;

        public override bool ActiveState => true;
        protected override AudioParamEQ GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioParamEQ value)
            => levelState.Audio.ParamEQEffects[AudioId] = new AudioParamEQState(value);
    }
}
