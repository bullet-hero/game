using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Drag-to-move on AudioTimelineView: shifts the track's whole span (duration is invariant) and
    /// AudioLayer atomically in one undo step - same reasoning as OpLevelObjectMove
    /// (Operations/Objects), its RectObject counterpart. Delta clamping (frame/layer bounds)
    /// happens in the caller before Init, same convention as that operation. AudioLayer is
    /// purely an SDK/editor-authoring field (no runtime state mirrors it, unlike RectObject.Layer
    /// -> Instances.Layers), so Apply only needs to touch the frame range.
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

            Apply(ref levelState, track.Span, level.Settings.Framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = level.Audio.Tracks[AudioId];
            track.Span = _prevSpan;
            track.AudioLayer = _prevLayer;

            Apply(ref levelState, _prevSpan, level.Settings.Framerate);
        }

        private void Apply(ref LevelState levelState, in FrameSpan span, int framerate)
        {
            levelState.Ids.UpdateAudioSpan(AudioId, span);
            levelState.Audio.SetFrameRange(AudioId, span, framerate);
        }
    }
}
