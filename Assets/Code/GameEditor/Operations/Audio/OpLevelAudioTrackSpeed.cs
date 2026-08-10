using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary> Sets how fast a track consumes its clip - see LevelTrack.Speed. </summary>
    public class OpLevelAudioTrackSpeed : AudioTrackFieldOperation<float>
    {
        public override string OperationNameKey => "op_level_audio_track_speed";

        private float _previous;

        public override bool ActiveLevel => true;
        protected override float GetValue(LevelTrack track)
        {
            _previous = track.Speed;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, float value) => track.Speed = value;

        public override bool ActiveState => true;
        protected override float GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, float value)
        {
            var instance = levelState.Audio.Instances[AudioId];
            instance.Speed = value;
            levelState.Audio.Instances[AudioId] = instance;
        }
    }
}
