using System;
using BH.Core;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.Audio
{
    // A separate operation rather than a caller-computed OpLevelAudioTrackSpan: the target span is
    // derived from the track's own OffsetTime/Speed plus the level's framerate and length, none of
    // which a view should be re-deriving, and the undo history reads it as its own kind of edit.

    /// <summary> Stretches an audio track to exactly as much of its clip as it can still play,
    /// cut off at the end of the level. </summary>
    public class OpLevelAudioTrackSpanFit : AudioTrackFieldOperation<FrameSpan>
    {
        public override string OperationNameKey => "op_level_audio_track_span_fit";

        /// <summary> Length of the track's clip in seconds, measured by the caller - an operation
        /// can't reach AudioRegistry. </summary>
        public float ClipLength;

        // AudioTrackFieldOperation.SetValue(ref LevelState, value) has no access to Level, so the
        // framerate the cached AudioInstance times are built from is captured on the way in.
        private int _framerate;

        // The state half runs after the model half and restores by value, so it needs the span the
        // track had BEFORE this operation wrote to it.
        private FrameSpan _previous;

        // Computed on the first Redo and reused forever after. Re-deriving it every Redo would let
        // an OffsetTime/Speed edit made between an Undo and a Redo change what this operation does,
        // which is exactly the way an undo chain stops being a chain.
        private OperationValueCached<FrameSpan> _target;

        public void Init(AudioId audioId, float clipLength)
        {
            base.Init(audioId, default);
            ClipLength = clipLength;
        }
        public override void Reset()
        {
            base.Reset();
            ClipLength = 0f;
            _framerate = 0;
            _previous = default;
            _target.Reset();
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Fps;
            if (!_target.Initialized)
            {
                var track = level.Audio.Tracks[AudioId];
                _target.Set(Fit(track.Span, ClipLength, track.OffsetTime, track.Speed,
                    _framerate, level.Settings.FrameDuration));
            }
            Value = _target.Get();

            base.Redo(level, meta, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            _framerate = level.Settings.Fps;
            base.Undo(level, meta, ref levelState);
        }

        // Start is deliberately untouched: this fits the LENGTH, it doesn't move the track. Anchors
        // survive for the same reason - whether an edge follows the parent is authored intent about
        // that edge, not a consequence of how long the clip happens to be.

        /// <summary> The span that covers exactly the part of the clip this track can still play,
        /// clipped by the end of the level. </summary>
        public static FrameSpan Fit(FrameSpan current, float clipLength, float offsetTime, float speed,
            int framerate, int frameDuration)
        {
            FrameRules.AssertFramerate(framerate);

            // How much clip is left ahead of the playhead, in clip seconds. Direction-agnostic:
            // OffsetTime is measured from whichever end the track starts at, so a reversed track
            // skips OffsetTime seconds of the clip's tail and still has the rest to play.
            var remaining = clipLength - offsetTime;

            // Level seconds, not clip seconds: speed is how much clip one second of level buys.
            var seconds = speed != 0f ? remaining / Math.Abs(speed) : 0f;

            // Up, never down: rounding a tail of a frame away would cut the clip off just before it
            // ends, which is the one outcome this button exists to avoid.
            var duration = seconds > 0f ? (int)Math.Ceiling(seconds * framerate) : 0;

            // How many frames are left from where the track starts - a COUNT, so it is measured
            // against the level's end BOUNDARY rather than against its length.
            var available = FrameRules.EndBoundaryOf(frameDuration) - current.StartFrame;
            duration = Math.Min(duration, available);

            // FrameSpan's own constructor would clamp this anyway; doing it here keeps the returned
            // value honest for a caller comparing against what it asked for.
            return current.WithDuration(Math.Max(duration, FrameRules.MinFrameDuration));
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
