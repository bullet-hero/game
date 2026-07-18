using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Reverb group. </summary>
    public class OpLevelAudioTrackReverb : AudioTrackFieldOperation<AudioReverb>
    {
        public override string OperationNameKey => "op_level_audio_track_reverb";

        private AudioReverb _previous;

        public override bool ActiveLevel => true;
        protected override AudioReverb GetValue(LevelTrack track)
        {
            _previous = track.Effects.Reverb;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioReverb value) => track.Effects.Reverb = value;

        public override bool ActiveState => true;
        protected override AudioReverb GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioReverb value)
            => levelState.Audio.ReverbEffects[AudioId] = new AudioReverbState(value);
    }
}
