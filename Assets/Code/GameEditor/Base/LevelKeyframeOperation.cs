using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.Shared.Collections;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    /// <summary>
    /// Non-generic surface of LevelKeyframeOperation&lt;,&gt; - lets callers (EventsTimelineView)
    /// Init whichever concrete OpXxx a level-global track maps to without needing its exact closed
    /// generic type, only its System.Type (for OperationPool.Get(Type)) and this interface. Mirrors
    /// IKeyframeOperation/IAudioKeyframeOperation's role, minus an id parameter - these tracks
    /// (CameraEvents/PostProcessingEvents/PlayerEvents/most of GameEvents) are single level-wide
    /// lists, not one list per ObjectId/AudioId.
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
    /// Level-global counterpart of KeyframeOperation&lt;TObject,TKeyframe,TKeyState&gt;/
    /// AudioKeyframeOperation&lt;TKeyframe,TKeyState&gt; - same Add/Remove/Move shape, but for a
    /// track with NO owning id at all (one List&lt;TKeyframe&gt; for the whole level, e.g.
    /// CameraEvents.Positions, PostProcessingEvents.Blooms, PlayerEvents.Visibles, most of
    /// GameEvents - see LevelKeyOperationTypes in Services.GameEditor for the full track list;
    /// GameEvents.Markers is the one exception, handled by its own direct LevelEditorOperation
    /// since it never makes it into LevelState at all - see OpGameKeyMarker).
    ///
    /// The runtime mirror here is a NativeSortedList&lt;int,TKeyState&gt; keyed DIRECTLY by frame
    /// (Camera/Player/PostProcessing/Themes groups in LevelState), unlike the other two hierarchies'
    /// NativeListedHashMap&lt;TId,TKeyState&gt; keyed by owning id - so the state side here needs
    /// none of KeyframeOperation.InsertState's manual index-shift dance (see that class's own doc
    /// comment for why a naive SetSlice/SetRange there would corrupt trailing entries): a
    /// NativeSortedList already keeps itself sorted by key, so Add/Remove is a plain key-based call.
    ///
    /// Constrained to IFrame (not IKeyframe) because two of today's leaves - Checkpoint
    /// (GameEvents.Checkpoints) and BoolKey (PlayerEvents.Visibles/Controls/Collisions) - have no
    /// Ease at all (they're not Keyframe subclasses). Ease, where a leaf's TKeyframe has one, is
    /// entirely that leaf's own concern via ToState - never read/written by this shared base.
    ///
    /// BuildNewKeyframe has a working default here (unlike the other two hierarchies, whose leaves
    /// each hand-roll it): every leaf's TKeyframe already has both a public parameterless
    /// constructor with meaningful defaults (BloomKey(), ShakeKey(), ThemeKeyframe(), ...) and its
    /// own Copy() (via IModel&lt;TSelf&gt;/ICopyable&lt;TSelf&gt;), so "nearest neighbor's value, or
    /// a fresh default" needs no per-field knowledge here - override only for a leaf that needs a
    /// level-wide (not per-track) default, e.g. OpGameKeyTheme picking an existing ThemeId.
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

            switch (Action)
            {
                case KeyframeAction.Add:
                    InsertKeyframe(level, framerate, Frame, BuildNewKeyframe(level, Frame), ref levelState);
                    break;
                case KeyframeAction.Remove:
                    _removedCache = RemoveKeyframe(level, Frame, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    // Same duplicate-frame guard as KeyframeOperation/AudioKeyframeOperation - see
                    // KeyframeOperation.Redo's own comment on why a same-frame collision is a no-op
                    // rather than silently overwriting.
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(GetKeyframes(level), Frame) >= 0;
                    if (_moveSkipped) break;

                    var moved = RemoveKeyframe(level, SourceFrame, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(level, framerate, Frame, moved, ref levelState);
                    break;
                }
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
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
                    if (_moveSkipped) break; // Redo never moved anything - mirror that no-op here

                    var moved = RemoveKeyframe(level, Frame, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(level, framerate, SourceFrame, moved, ref levelState);
                    break;
                }
            }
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

        /// <summary> New keyframe's value = nearest existing neighbor's value (copied), or a fresh
        /// TKeyframe() default if the track is empty. Override only for a leaf that needs a
        /// level-wide (not per-track) default - see OpGameKeyTheme. </summary>
        protected virtual TKeyframe BuildNewKeyframe(Level level, int frame)
        {
            var nearest = FindNearest(GetKeyframes(level), frame);
            var keyframe = nearest != null ? nearest.Copy() : new TKeyframe();
            keyframe.Frame = frame;
            return keyframe;
        }
    }
}
