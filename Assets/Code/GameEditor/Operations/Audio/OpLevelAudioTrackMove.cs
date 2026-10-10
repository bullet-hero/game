using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Drag-to-move on AudioTimelineView: shifts the span (duration invariant) and AudioLayer in one undo
    /// step, like OpLevelObjectMove. Delta clamping is the caller's; AudioLayer has no runtime mirror.
    /// </summary>
    public class OpLevelAudioTrackMove : LevelEditorOperation
    {
        public AudioId AudioId;
        public int DeltaFrame;
        public int DeltaLayer;

        private FrameSpan _prevSpan;
        private int _prevLayer;

        public override string OperationNameKey => "op_level_audio_track_move";

        public void Init(AudioId audioId, int deltaFrame, int deltaLayer)
        {
            AudioId = audioId;
            DeltaFrame = deltaFrame;
            DeltaLayer = deltaLayer;
        }
        public override void Reset()
        {
            AudioId = AudioId.Null;
            DeltaFrame = 0;
            DeltaLayer = 0;
            _prevSpan = default;
            _prevLayer = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = level.Audio.Tracks[AudioId];
            _prevSpan = track.Span;
            _prevLayer = track.AudioLayer;

            track.Span = _prevSpan.Shifted(DeltaFrame);
            track.AudioLayer = _prevLayer + DeltaLayer;

            Apply(ref levelState, track.Span, level.Settings.Fps);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = level.Audio.Tracks[AudioId];
            track.Span = _prevSpan;
            track.AudioLayer = _prevLayer;

            Apply(ref levelState, _prevSpan, level.Settings.Fps);
        }

        private void Apply(ref LevelState levelState, in FrameSpan span, int framerate)
        {
            levelState.Ids.UpdateAudioSpan(AudioId, span);
            levelState.Audio.SetFrameRange(AudioId, span, framerate);
        }
    }
}
