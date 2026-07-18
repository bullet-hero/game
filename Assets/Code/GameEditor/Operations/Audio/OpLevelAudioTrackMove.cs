using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    /// <summary>
    /// Drag-to-move on AudioTimelineView: shifts StartFrame/EndFrame (preserving duration) and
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

        private int _prevStart;
        private int _prevEnd;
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
            _prevStart = 0;
            _prevEnd = 0;
            _prevLayer = 0;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = FindTrack(level, AudioId);
            _prevStart = track.StartFrame;
            _prevEnd = track.EndFrame;
            _prevLayer = track.AudioLayer;

            track.StartFrame = _prevStart + DeltaFrame;
            track.EndFrame = _prevEnd + DeltaFrame;
            track.AudioLayer = _prevLayer + DeltaLayer;

            Apply(ref levelState, track.StartFrame, track.EndFrame, level.Settings.Framerate);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = FindTrack(level, AudioId);
            track.StartFrame = _prevStart;
            track.EndFrame = _prevEnd;
            track.AudioLayer = _prevLayer;

            Apply(ref levelState, _prevStart, _prevEnd, level.Settings.Framerate);
        }

        private void Apply(ref LevelState levelState, int startFrame, int endFrame, int framerate)
        {
            levelState.Ids.Audio2Id.Remove(AudioId);
            levelState.Ids.Audio2Id.Add(startFrame, endFrame, AudioId);
            levelState.Audio.SetFrameRange(AudioId, startFrame, endFrame, framerate);
        }

        private static LevelTrack FindTrack(Level level, AudioId audioId)
        {
            var tracks = level.Audio.Tracks;
            for (var i = 0; i < tracks.Count; i++)
                if (tracks[i].AudioId == audioId)
                    return tracks[i];
            return null;
        }
    }
}
