using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Compressor group. </summary>
    public class OpLevelAudioTrackCompressor : AudioTrackFieldOperation<AudioCompressor>
    {
        public override string OperationNameKey => "op_level_audio_track_compressor";

        private AudioCompressor _previous;

        public override bool ActiveLevel => true;
        protected override AudioCompressor GetValue(LevelTrack track)
        {
            _previous = track.Effects.Compressor;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioCompressor value) => track.Effects.Compressor = value;

        public override bool ActiveState => true;
        protected override AudioCompressor GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioCompressor value)
            => levelState.Audio.CompressorEffects[AudioId] = new AudioCompressorState(value);
    }
}
