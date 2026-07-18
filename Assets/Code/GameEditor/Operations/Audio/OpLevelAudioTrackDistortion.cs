using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Distortion group. </summary>
    public class OpLevelAudioTrackDistortion : AudioTrackFieldOperation<AudioDistortion>
    {
        public override string OperationNameKey => "op_level_audio_track_distortion";

        private AudioDistortion _previous;

        public override bool ActiveLevel => true;
        protected override AudioDistortion GetValue(LevelTrack track)
        {
            _previous = track.Effects.Distortion;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioDistortion value) => track.Effects.Distortion = value;

        public override bool ActiveState => true;
        protected override AudioDistortion GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioDistortion value)
            => levelState.Audio.DistortionEffects[AudioId] = new AudioDistortionState(value);
    }
}
