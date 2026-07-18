using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    public class OpLevelAudioTrackName : AudioTrackFieldOperation<string>
    {
        public override string OperationNameKey => "op_level_audio_track_name";

        public override bool ActiveLevel => true;
        protected override string GetValue(LevelTrack track) => track.Name;
        protected override void SetValue(LevelTrack track, string value) => track.Name = value;
    }
}
