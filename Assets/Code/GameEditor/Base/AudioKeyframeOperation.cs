using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Audio;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of AudioKeyframeOperation&lt;,&gt; for callers holding only a System.Type
    /// (OperationPool.Get(Type)); IKeyframeOperation's counterpart for audio tracks.
    /// </summary>
    public interface IAudioKeyframeOperation
    {
        void InitAdd(AudioId audioId, int frame);
        void InitRemove(AudioId audioId, int frame);
        void InitMove(AudioId audioId, int sourceFrame, int targetFrame);
        bool MoveSkipped { get; }
    }

    /// <summary>
    /// LevelTrack (audio) counterpart of KeyframeOperation&lt;,,&gt;: the same sorted Add/Remove/Move keyed
    /// by AudioId, with the same InsertState trap (Docs/Architecture/LEVEL_OPERATIONS.md).
    /// </summary>
    public abstract class AudioKeyframeOperation<TKeyframe, TKeyState> : LevelEditorOperation, IAudioKeyframeOperation
        where TKeyframe : class, IKeyframe
        where TKeyState : unmanaged, IKeyframeState
    {
        public AudioId AudioId;
        public KeyframeAction Action;
        /// <summary> Add/Remove: target frame. Move: the NEW frame. </summary>
        public int Frame;
        /// <summary> Move only: the OLD frame. </summary>
        public int SourceFrame;

        private TKeyframe _removedCache;
        private bool _moveSkipped;
        public bool MoveSkipped => _moveSkipped;

        // Same refusal as KeyframeOperation: Add onto an occupied frame, Remove/Move of an empty one.
        private bool _refused;

        public override bool WasRefused => _refused || _moveSkipped;

        public void InitAdd(AudioId audioId, int frame)
        {
            AudioId = audioId;
            Action = KeyframeAction.Add;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitRemove(AudioId audioId, int frame)
        {
            AudioId = audioId;
            Action = KeyframeAction.Remove;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitMove(AudioId audioId, int sourceFrame, int targetFrame)
        {
            AudioId = audioId;
            Action = KeyframeAction.Move;
            SourceFrame = sourceFrame;
            Frame = targetFrame;
        }

        public override void Reset()
        {
            AudioId = AudioId.Null;
            Action = default;
            Frame = FrameRules.NoFrame;
            SourceFrame = FrameRules.NoFrame;
            _removedCache = null;
            _moveSkipped = false;
            _refused = false;
        }

        public override string OperationNameKey => Action switch
        {
            KeyframeAction.Add => "op_keyframe_add",
            KeyframeAction.Remove => "op_keyframe_remove",
            KeyframeAction.Move => "op_keyframe_move",
            _ => "op_keyframe_add",
        };

        // An audio track is addressed by AudioId, which is its own namespace - see AudioId.
        public override string Describe(Level level) => OperationDetails.Join(
            "audio #" + AudioId.value,
            Action == KeyframeAction.Move
                ? OperationDetails.FrameMove(SourceFrame, Frame)
                : OperationDetails.Frame(Frame));

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var track = level.Audio.Tracks[AudioId];
            var framerate = level.Settings.Fps;
            var keyframes = GetKeyframes(track);
            _refused = false;
            _moveSkipped = false;

            switch (Action)
            {
                case KeyframeAction.Add:
                    if (FindIndexByFrame(keyframes, Frame) >= 0)
                    {
                        Refuse($"audio {AudioId.value} already has a keyframe on frame {Frame}");
                        break;
                    }

                    InsertKeyframe(track, framerate, Frame, BuildNewKeyframe(track, Frame), ref levelState);
                    break;
                case KeyframeAction.Remove:
                    if (FindIndexByFrame(keyframes, Frame) < 0)
                    {
                        Refuse($"audio {AudioId.value} has no keyframe on frame {Frame}");
                        break;
                    }

                    _removedCache = RemoveKeyframe(track, Frame, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(keyframes, Frame) >= 0;
                    if (_moveSkipped) break;

                    if (FindIndexByFrame(keyframes, SourceFrame) < 0)
                    {
                        Refuse($"audio {AudioId.value} has no keyframe on frame {SourceFrame}");
                        break;
                    }

                    var moved = RemoveKeyframe(track, SourceFrame, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(track, framerate, Frame, moved, ref levelState);
                    break;
                }
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (WasRefused) return; // Redo wrote nothing - mirror that no-op here

            var track = level.Audio.Tracks[AudioId];
            var framerate = level.Settings.Fps;

            switch (Action)
            {
                case KeyframeAction.Add:
                    RemoveKeyframe(track, Frame, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    InsertKeyframe(track, framerate, Frame, _removedCache, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    var moved = RemoveKeyframe(track, Frame, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(track, framerate, SourceFrame, moved, ref levelState);
                    break;
                }
            }
        }

        private void Refuse(string reason)
        {
            _refused = true;
            BHLogger.LogWarning($"{OperationNameKey} refused: {reason}");
        }

        // ==================== shared sorted List<TKeyframe> + native group primitives ====================
        // Identical to KeyframeOperation<,,>'s own copies - see that class for the detailed
        // rationale behind InsertState's manual shift (NOT group.SetSlice/SetRange).

        private void InsertKeyframe(LevelTrack track, int framerate, int frame, TKeyframe keyframe, ref LevelState levelState)
        {
            var list = GetKeyframes(track);
            var index = FindInsertIndex(list, frame);
            list.Insert(index, keyframe);
            InsertState(ref levelState, index, ToState(keyframe, framerate));
        }
        private TKeyframe RemoveKeyframe(LevelTrack track, int frame, ref LevelState levelState)
        {
            var list = GetKeyframes(track);
            var index = FindIndexByFrame(list, frame);
            var removed = list[index];
            list.RemoveAt(index);
            RemoveState(ref levelState, index);
            return removed;
        }

        private void InsertState(ref LevelState levelState, int index, TKeyState state)
        {
            var group = GetGroup(ref levelState);
            if (!group.ContainsKey(AudioId))
                group.AddRange(AudioId);

            group.Add(AudioId, state);
            group.TryGetLength(AudioId, out var length);
            var lastIndex = length - 1;
            if (index == lastIndex) return;

            var moving = group.GetElement(AudioId, lastIndex);
            for (var i = lastIndex; i > index; i--)
                group.SetElement(AudioId, i, group.GetElement(AudioId, i - 1));
            group.SetElement(AudioId, index, moving);
        }
        private void RemoveState(ref LevelState levelState, int index)
        {
            var group = GetGroup(ref levelState);
            group.RemoveAt(AudioId, index);
        }

        protected static int FindIndexByFrame(List<TKeyframe> list, int frame)
        {
            var lo = 0;
            var hi = list.Count - 1;
            while (lo <= hi)
            {
                var mid = (lo + hi) / 2;
                var midFrame = list[mid].Frame;
                if (midFrame == frame) return mid;
                if (midFrame < frame) lo = mid + 1;
                else hi = mid - 1;
            }
            return -1;
        }
        protected static int FindInsertIndex(List<TKeyframe> list, int frame)
        {
            var lo = 0;
            var hi = list.Count;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (list[mid].Frame < frame) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
        /// <summary> Closest existing keyframe to `frame` by |Frame - frame|, or null if `list` is empty. </summary>
        protected static TKeyframe FindNearest(List<TKeyframe> list, int frame)
        {
            if (list.Count == 0) return null;

            var insertIndex = FindInsertIndex(list, frame);
            if (insertIndex == 0) return list[0];
            if (insertIndex == list.Count) return list[^1];

            var before = list[insertIndex - 1];
            var after = list[insertIndex];
            return frame - before.Frame <= after.Frame - frame ? before : after;
        }

        // ==================== leaf glue ====================

        protected abstract List<TKeyframe> GetKeyframes(LevelTrack track);
        protected abstract NativeListedHashMap<AudioId, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
        /// <summary> New keyframe's value = nearest existing neighbor's value, or an AudioRules default if the track is empty. </summary>
        protected abstract TKeyframe BuildNewKeyframe(LevelTrack track, int frame);
    }
}
