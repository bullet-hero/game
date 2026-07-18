using BH.Core;
using BH.Core.Models.States;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.AudioEffects;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> See OpLevelAudioTrackLowpass's doc comment - same shape, Echo group. </summary>
    public class OpLevelAudioTrackEcho : AudioTrackFieldOperation<AudioEcho>
    {
        public override string OperationNameKey => "op_level_audio_track_echo";

        private AudioEcho _previous;

        public override bool ActiveLevel => true;
        protected override AudioEcho GetValue(LevelTrack track)
        {
            _previous = track.Effects.Echo;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioEcho value) => track.Effects.Echo = value;

        public override bool ActiveState => true;
        protected override AudioEcho GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioEcho value)
            => levelState.Audio.EchoEffects[AudioId] = new AudioEchoState(value);
    }
}
