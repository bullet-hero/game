using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives.Resources;

namespace BH.GameEditor.Operations.Audio
{
    public class OpLevelAudioTrackResourceId : AudioTrackFieldOperation<AudioResourceId>
    {
        public override string OperationNameKey => "op_level_audio_track_resource_id";

        private AudioResourceId _previous;

        public override bool ActiveLevel => true;
        protected override AudioResourceId GetValue(LevelTrack track)
        {
            _previous = track.AudioResourceId;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, AudioResourceId value) => track.AudioResourceId = value;

        public override bool ActiveState => true;
        protected override AudioResourceId GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, AudioResourceId value)
        {
            var instance = levelState.Audio.Instances[AudioId];
            instance.AudioResourceId = value;
            levelState.Audio.Instances[AudioId] = instance;
        }
    }
}
