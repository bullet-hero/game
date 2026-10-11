using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of LevelKeyframeOperation&lt;,&gt; for callers holding only a System.Type
    /// (EventsTimelineView); no id parameter: these tracks are single level-wide lists.
    /// </summary>
    public interface ILevelKeyframeOperation
    {
        void InitAdd(int frame);
        void InitRemove(int frame);
        void InitMove(int sourceFrame, int targetFrame);
        /// <summary> Move only, valid right after Execute(): true if the target frame was already
        /// occupied by a different keyframe and the move was rejected (no-op) to avoid duplicate
        /// frames on the same track. Callers that re-select the "moved" key should check this first. </summary>
        bool MoveSkipped { get; }
    }

    /// <summary>
    /// Level-global counterpart of KeyframeOperation: a track with NO owning id, state in a frame-keyed
    /// NativeSortedList (no InsertState shift); TKeyframe is IFrame (Checkpoint has no Ease).
    /// </summary>
    public abstract class LevelKeyframeOperation<TKeyframe, TKeyState> : LevelEditorOperation, ILevelKeyframeOperation
        where TKeyframe : class, IFrame, ICopyable<TKeyframe>, new()
        where TKeyState : unmanaged, IKeyframeState
    {
        public KeyframeAction Action;
        /// <summary> Add/Remove: target frame. Move: the NEW frame. </summary>
        public int Frame;
        /// <summary> Move only: the OLD frame. </summary>
        public int SourceFrame;

        private TKeyframe _removedCache; // Remove: the removed keyframe, needed to re-insert on Undo.
        private bool _moveSkipped;
        public bool MoveSkipped => _moveSkipped;

        // Same refusal as KeyframeOperation: Add onto an occupied frame, Remove/Move of an empty one.
        private bool _refused;

        public override bool WasRefused => _refused || _moveSkipped;

        public void InitAdd(int frame)
        {
            Action = KeyframeAction.Add;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitRemove(int frame)
        {
            Action = KeyframeAction.Remove;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitMove(int sourceFrame, int targetFrame)
        {
            Action = KeyframeAction.Move;
            SourceFrame = sourceFrame;
            Frame = targetFrame;
        }

        public override void Reset()
        {
            Action = default;
            Frame = FrameRules.NoFrame;
            SourceFrame = FrameRules.NoFrame;
            _removedCache = null;
            _moveSkipped = false;
            _refused = false;
        }

        /// <summary> Localization key for Action == Add. See leaves' overrides for the naming
        /// pattern, e.g. "op_key_camera_position_add". </summary>
        protected abstract string AddNameKey { get; }
        /// <summary> Localization key for Action == Remove. </summary>
        protected abstract string RemoveNameKey { get; }
        /// <summary> Localization key for Action == Move. </summary>
        protected abstract string MoveNameKey { get; }

        public override string OperationNameKey => Action switch
        {
            KeyframeAction.Add => AddNameKey,
            KeyframeAction.Remove => RemoveNameKey,
            KeyframeAction.Move => MoveNameKey,
            _ => AddNameKey,
        };

        // A level-global track has no object to name, so the frames are the whole detail.
        public override string Describe(Level level) => Action == KeyframeAction.Move
            ? OperationDetails.FrameMove(SourceFrame, Frame)
            : OperationDetails.Frame(Frame);

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var framerate = level.Settings.Fps;
            var keyframes = GetKeyframes(level);
            _refused = false;
            _moveSkipped = false;

            switch (Action)
            {
                case KeyframeAction.Add:
                    if (FindIndexByFrame(keyframes, Frame) >= 0)
                    {
                        Refuse($"the track already has a keyframe on frame {Frame}");
                        break;
                    }

                    InsertKeyframe(level, framerate, Frame, BuildNewKeyframe(level, Frame), ref levelState);
                    break;
                case KeyframeAction.Remove:
                    if (FindIndexByFrame(keyframes, Frame) < 0)
                    {
                        Refuse($"the track has no keyframe on frame {Frame}");
                        break;
                    }

                    _removedCache = RemoveKeyframe(level, Frame, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    // Same duplicate-frame guard as KeyframeOperation/AudioKeyframeOperation - see
                    // KeyframeOperation.Redo's own comment on why a same-frame collision is a no-op
                    // rather than silently overwriting.
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(keyframes, Frame) >= 0;
                    if (_moveSkipped) break;

                    if (FindIndexByFrame(keyframes, SourceFrame) < 0)
                    {
                        Refuse($"the track has no keyframe on frame {SourceFrame}");
                        break;
                    }

                    var moved = RemoveKeyframe(level, SourceFrame, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(level, framerate, Frame, moved, ref levelState);
                    break;
                }
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (WasRefused) return; // Redo wrote nothing - mirror that no-op here

            var framerate = level.Settings.Fps;

            switch (Action)
            {
                case KeyframeAction.Add:
                    RemoveKeyframe(level, Frame, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    InsertKeyframe(level, framerate, Frame, _removedCache, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    var moved = RemoveKeyframe(level, Frame, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(level, framerate, SourceFrame, moved, ref levelState);
                    break;
                }
            }
        }

        private void Refuse(string reason)
        {
            _refused = true;
            BHLogger.LogWarning($"{OperationNameKey} refused: {reason}");
        }

        // ==================== shared sorted List<TKeyframe> + NativeSortedList<int,TKeyState> primitives ====================

        private void InsertKeyframe(Level level, int framerate, int frame, TKeyframe keyframe, ref LevelState levelState)
        {
            var list = GetKeyframes(level);
            var index = FindInsertIndex(list, frame);
            list.Insert(index, keyframe);
            GetGroup(ref levelState).Add(frame, ToState(keyframe, framerate));
            AddManaged(frame, keyframe, ref levelState);
        }
        private TKeyframe RemoveKeyframe(Level level, int frame, ref LevelState levelState)
        {
            var list = GetKeyframes(level);
            var index = FindIndexByFrame(list, frame);
            var removed = list[index];
            list.RemoveAt(index);
            GetGroup(ref levelState).Remove(frame);
            RemoveManaged(frame, ref levelState);
            return removed;
        }

        // The managed half of a track whose payload does not fit in its unmanaged TKeyState (today:
        // ColorCurves' eight curves, in LevelState.ColorCurves). A Move is spelled as a remove plus
        // an insert here, so it needs no hook of its own - the pair already re-keys it.

        /// <summary> Called after a keyframe was inserted at `frame`. </summary>
        protected virtual void AddManaged(int frame, TKeyframe keyframe, ref LevelState levelState)
        {
        }

        /// <summary> Called after the keyframe on `frame` was removed. </summary>
        protected virtual void RemoveManaged(int frame, ref LevelState levelState)
        {
        }

        // Identical shape to KeyframeOperation<,,>/AudioKeyframeOperation<,>'s own copies - see
        // KeyframeOperation for the detailed rationale. Duplicated rather than shared across the
        // three hierarchies on purpose (matches AudioKeyframeOperation's own precedent).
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

        // AddNameKey/RemoveNameKey/MoveNameKey are declared above OperationNameKey since every leaf
        // must override them right alongside it - see leaves for the naming pattern.
        protected abstract List<TKeyframe> GetKeyframes(Level level);
        protected abstract NativeSortedList<int, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);

        /// <summary> New keyframe's value = nearest existing neighbor's value (copied), or
        /// <see cref="BuildEmptyTrackKeyframe"/> if the track is empty. Override only for a leaf that
        /// needs a level-wide (not per-track) default - see OpGameKeyTheme. </summary>
        protected virtual TKeyframe BuildNewKeyframe(Level level, int frame)
        {
            var nearest = FindNearest(GetKeyframes(level), frame);
            var keyframe = nearest != null ? nearest.Copy() : BuildEmptyTrackKeyframe();
            keyframe.Frame = frame;
            return keyframe;
        }

        /// <summary> The first key of an empty track. Override where the runtime's empty-track
        /// fallback is not TKeyframe's own default, so adding a key changes nothing on screen. </summary>
        protected virtual TKeyframe BuildEmptyTrackKeyframe() => new();
    }
}
