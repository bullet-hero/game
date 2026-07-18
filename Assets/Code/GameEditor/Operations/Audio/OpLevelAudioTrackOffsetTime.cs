using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    public class OpLevelAudioTrackOffsetTime : AudioTrackFieldOperation<float>
    {
        public override string OperationNameKey => "op_level_audio_track_offset_local_time";

        private float _previous;

        public override bool ActiveLevel => true;
        protected override float GetValue(LevelTrack track)
        {
            _previous = track.OffsetTime;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, float value) => track.OffsetTime = value;

        public override bool ActiveState => true;
        protected override float GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, float value)
        {
            var instance = levelState.Audio.Instances[AudioId];
            instance.OffsetTime = value;
            levelState.Audio.Instances[AudioId] = instance;
        }
    }
}
