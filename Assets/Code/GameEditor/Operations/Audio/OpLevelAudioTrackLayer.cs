using BH.GameEditor.Base;
using BH.SDK.Models.Audio;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// AudioLayer is purely an SDK/editor-authoring field, like RectObject.Layer - no runtime
    /// state mirrors it (see OpLevelAudioTrackMove's own comment), so ActiveState stays false.
    /// </summary>
    public class OpLevelAudioTrackLayer : AudioTrackFieldOperation<int>
    {
        public override string OperationNameKey => "op_level_audio_track_layer";

        public override bool ActiveLevel => true;
        protected override int GetValue(LevelTrack track) => track.AudioLayer;
        protected override void SetValue(LevelTrack track, int value) => track.AudioLayer = value;
    }
}
