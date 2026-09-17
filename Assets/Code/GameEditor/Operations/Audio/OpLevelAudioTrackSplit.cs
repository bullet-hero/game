using System;
using System.Collections.Generic;
using BH.Core;
using BH.Core.Utils;
using BH.GameEditor.Base;
using BH.GameEditor.Values;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using BH.Shared.Logging;

namespace BH.GameEditor.Operations.Audio
{
    // The Scissors tool's audio half. A track carries two independent positions - where it sits on the
    // level timeline (Span) and where its playhead sits inside the clip (OffsetTime) - so cutting
    // one means advancing the second by exactly the amount of clip the left half consumed.
    // Everything else (resource, Speed, lane, DSP effects) is carried over untouched: the two
    // halves are one track that now starts twice.

    /// <summary> Cuts an audio track in two at one frame. </summary>
    public class OpLevelAudioTrackSplit : LevelEditorOperation
    {
        public AudioId AudioId;
        public int CutFrame;

        private OperationValueCached<LevelTrack> _rightCache;
        private FrameSpan _previousSpan;

        // The left half loses keyframes, and a keyframe list is the one thing Undo cannot rebuild
        // from what is left behind - so what was there before THIS application is kept whole, the
        // same "capture right before applying" shape ModificationRecorder uses.
        private List<FloatKey> _previousVolumes;
        private List<FloatKey> _previousStereoPans;

        public override string OperationNameKey => "op_level_audio_track_split";

        public void Init(AudioId audioId, int cutFrame)
        {
            AudioId = audioId;
            CutFrame = cutFrame;
        }
        public override void Reset()
        {
            AudioId = AudioId.Null;
            CutFrame = FrameRules.NoFrame;
            _rightCache.Reset();
            _previousSpan = default;
            _previousVolumes = null;
            _previousStereoPans = null;
        }

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!level.Audio.Tracks.TryGetValue(AudioId, out var track)) return;

            var framerate = level.Settings.Fps;
            var authored = track.Span;
            if (ObjectSplitMath.Classify(authored, CutFrame) != SplitSide.Both)
            {
                BHLogger.LogWarning($"Frame {CutFrame} is not inside audio track {AudioId} - nothing to cut.");
                return;
            }

            ObjectSplitMath.SplitSpan(authored, CutFrame, out var left, out var rightSpan);

            LevelTrack right;
            if (_rightCache.Initialized) right = _rightCache.Get();
            else
            {
                right = track.Copy();
                right.AudioId = level.Settings.GetNextAudioId();
                right.Span = rightSpan;
                right.OffsetTime = SplitOffsetTime(track.OffsetTime, CutFrame - authored.StartFrame,
                    track.Speed, framerate);
                TakeRightKeyframes(right, authored);
                _rightCache.Set(right);
            }

            _previousSpan = authored;
            _previousVolumes = track.Effects.Volumes.CopyList();
            _previousStereoPans = track.Effects.StereoPans.CopyList();

            track.Span = left;
            DropRightKeyframes(track, authored);

            level.Audio.Tracks.Add(right.AudioId, right);

            // The left half keeps its own AudioId, so its LevelState entry is rebuilt rather than
            // added - its span, and with it every cached frame range, just changed underneath it.
            StateBuilder.RemoveAudioTrack(AudioId, ref levelState);
            StateBuilder.AddAudioTrack(track, ref levelState, framerate);
            StateBuilder.AddAudioTrack(right, ref levelState, framerate);
        }

        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (!_rightCache.Initialized) return;
            if (!level.Audio.Tracks.TryGetValue(AudioId, out var track)) return;

            var right = _rightCache.Get();
            level.Audio.Tracks.Remove(right.AudioId);
            StateBuilder.RemoveAudioTrack(right.AudioId, ref levelState);

            track.Span = _previousSpan;
            if (_previousVolumes != null) track.Effects.Volumes = _previousVolumes.CopyList();
            if (_previousStereoPans != null) track.Effects.StereoPans = _previousStereoPans.CopyList();

            StateBuilder.RemoveAudioTrack(AudioId, ref levelState);
            StateBuilder.AddAudioTrack(track, ref levelState, level.Settings.Fps);
        }

        /// <summary>
        /// Where inside the clip the right half starts. Direction-agnostic on Speed for the same
        /// reason <see cref="OpLevelAudioTrackSpanFit.Fit"/> is: OffsetTime is measured from
        /// whichever end of the clip the track starts at, and what advances with the track is the
        /// distance travelled from that end - which grows at |Speed| either way.
        /// </summary>
        public static float SplitOffsetTime(float offsetTime, int elapsedFrames, float speed, int framerate)
        {
            if (framerate <= 0) return offsetTime;

            var travelled = elapsedFrames / (float)framerate * Math.Abs(speed);
            return Math.Clamp(offsetTime + travelled, AudioRules.MinOffsetTime, AudioRules.MaxOffsetTime);
        }

        // Volume and StereoPan are stored local to the track's own span, exactly like an object's
        // keyframes, so they divide by the same rule - and a key sitting ON the cut belongs to the
        // right half, whose first frame it is.

        /// <summary> Keeps the keys at or past the cut, renumbered into the right half's own span. </summary>
        private void TakeRightKeyframes(LevelTrack right, FrameSpan authored)
        {
            Take(right.Effects.Volumes);
            Take(right.Effects.StereoPans);
            return;

            void Take(List<FloatKey> keys)
            {
                for (var i = keys.Count - 1; i >= 0; i--)
                {
                    if (ObjectSplitMath.MapKeyframe(authored, CutFrame, keys[i].Frame, out var rightLocal))
                        keys[i].Frame = rightLocal;
                    else keys.RemoveAt(i);
                }
            }
        }

        /// <summary> Drops what moved right. The left half keeps its StartFrame, so what stays needs
        /// no renumbering at all. </summary>
        private void DropRightKeyframes(LevelTrack left, FrameSpan authored)
        {
            Drop(left.Effects.Volumes);
            Drop(left.Effects.StereoPans);
            return;

            void Drop(List<FloatKey> keys)
            {
                for (var i = keys.Count - 1; i >= 0; i--)
                    if (ObjectSplitMath.MapKeyframe(authored, CutFrame, keys[i].Frame, out _))
                        keys.RemoveAt(i);
            }
        }
    }
}
