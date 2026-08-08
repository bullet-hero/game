using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;

namespace BH.GameEditor.Operations.Audio
{
    // The audio twin of OpLevelObjectSpan, and it replaces OpLevelAudioTrackStartFrame/EndFrame for
    // the same reason. No cascade here: a track has no children, and nothing is parented to one.

    /// <summary> Sets an audio track's whole stretch of the timeline at once. </summary>
    public class OpLevelAudioTrackSpan : AudioTrackFieldOperation<FrameSpan>
    {
        public override string OperationNameKey => "op_level_audio_track_span";

        // AudioTrackFieldOperation.SetValue(ref LevelState, value) has no access to Level, so the
        // framerate the cached AudioInstance times are built from is captured on the way in.
        private int _framerate;

        // The state half runs after the model half and restores by value, so it needs the span the
        // track had BEFORE this operation wrote to it.
        private FrameSpan _previous;

        public override void Reset()
        {
            base.Reset();
            _framerate = 0;
            _previous = default;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Redo(level, meta, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Framerate;
            base.Undo(level, meta, ref levelState);
        }

        public override bool ActiveLevel => true;
        protected override FrameSpan GetValue(LevelTrack track)
        {
            _previous = track.Span;
            return _previous;
        }
        protected override void SetValue(LevelTrack track, FrameSpan value) => track.Span = value;

        public override bool ActiveState => true;
        protected override FrameSpan GetValue(ref LevelState levelState) => _previous;
        protected override void SetValue(ref LevelState levelState, FrameSpan value)
        {
            levelState.Ids.UpdateAudioSpan(AudioId, value);
            levelState.Audio.SetFrameRange(AudioId, value, _framerate);
        }
    }
}
