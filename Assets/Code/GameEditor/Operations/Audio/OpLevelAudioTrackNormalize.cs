using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Normalize group. </summary>
    public class OpLevelAudioTrackNormalize : AudioTrackFieldOperation<AudioNormalize>
    {
        public override string OperationNameKey => "op_level_audio_track_normalize";

        private AudioNormalize _previous;

        public override bool ActiveLevel => true;
        protected override AudioNormalize GetValue(LevelTrack track)
        {
            _previous = track.Effects.Normalize;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioNormalize value) => track.Effects.Normalize = value;

        public override bool ActiveState => true;
        protected override AudioNormalize GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioNormalize value)
            => levelState.Audio.NormalizeEffects[AudioId] = new AudioNormalizeState(value);
    }
}
