using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared.Collections;
using BH.Shared.Logging;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    public enum KeyframeAction : byte { Add, Remove, Move }

    /// <summary>
    /// Non-generic surface of KeyframeOperation&lt;,,&gt; for callers holding only a System.Type
    /// (LocalTimelineView).
    /// </summary>
    public interface IKeyframeOperation
    {
        void InitAdd(ObjectId objectId, int frame);
        void InitRemove(ObjectId objectId, int frame);
        void InitMove(ObjectId objectId, int sourceFrame, int targetFrame);
        /// <summary> Move only, valid right after Execute(): true if the target frame was already
        /// occupied by a different keyframe and the move was rejected (no-op) to avoid duplicate
        /// frames on the same track. Callers that re-select the "moved" key should check this first. </summary>
        bool MoveSkipped { get; }
    }

    /// <summary>
    /// Shared Add/Remove/Move of one keyframe on one track of one object; leaves wire the 4 abstract
    /// accessors. TKeyframe is IKeyframe, not Keyframe: ShapeObject.Colors is a List&lt;IColor4X4Key&gt;.
    /// </summary>
    public abstract class KeyframeOperation<TObject, TKeyframe, TKeyState> : LevelEditorOperation, IKeyframeOperation
        where TObject : RectObject
        where TKeyframe : class, IKeyframe, ICopyable<TKeyframe>
        where TKeyState : unmanaged, IKeyframeState
    {
        public ObjectId ObjectId;
        public KeyframeAction Action;
        /// <summary> Add/Remove: target frame. Move: the NEW frame. </summary>
        public int Frame;
        /// <summary> Move only: the OLD frame. </summary>
        public int SourceFrame;

        private TKeyframe _removedCache; // Remove: the removed keyframe, needed to re-insert on Undo.
        // Move only: Redo found Frame held by a DIFFERENT keyframe and skipped (frames are unique); Undo
        // mirrors the no-op so the pair stays symmetric.
        private bool _moveSkipped;
        public bool MoveSkipped => _moveSkipped;

        // Add onto an occupied frame, Remove or Move of a frame holding no key: no write at all.
        private bool _refused;

        public override bool WasRefused => _refused || _moveSkipped;

        // The track's ModificationFields id. The recorded value is the WHOLE keyframe list (a track-level
        // override): Add/Remove/Move change which elements exist. The key CAN address one keyframe; none
        // does.
        protected virtual int ModificationField => ModificationFields.None;

        // Opt-in like ModificationField; structural edits count too (a UV track flips the verdict by merely
        // becoming non-empty). Honoured only under syncLevelState: a template-inner id can collide with a
        // level one.
        protected virtual bool ResyncsShaderVerdict => false;

        private PrefabObject _modifiedPlacement;
        private ModificationKey _modifiedKey;
        private Modification _cachedModification;

        public void InitAdd(ObjectId objectId, int frame)
        {
            ObjectId = objectId;
            Action = KeyframeAction.Add;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitRemove(ObjectId objectId, int frame)
        {
            ObjectId = objectId;
            Action = KeyframeAction.Remove;
            Frame = frame;
            SourceFrame = FrameRules.NoFrame;
        }
        public void InitMove(ObjectId objectId, int sourceFrame, int targetFrame)
        {
            ObjectId = objectId;
            Action = KeyframeAction.Move;
            SourceFrame = sourceFrame;
            Frame = targetFrame;
        }

        public override void Reset()
        {
            ObjectId = ObjectId.Null;
            Action = default;
            Frame = FrameRules.NoFrame;
            SourceFrame = FrameRules.NoFrame;
            _removedCache = null;
            _moveSkipped = false;
            _refused = false;

            _modifiedPlacement = null;
            _modifiedKey = default;
            _cachedModification = null;
        }

        public override string OperationNameKey => Action switch
        {
            KeyframeAction.Add => "op_keyframe_add",
            KeyframeAction.Remove => "op_keyframe_remove",
            KeyframeAction.Move => "op_keyframe_move",
            _ => "op_keyframe_add",
        };

        public override string Describe(Level level) => OperationDetails.Join(
            OperationDetails.Object(TargetScope ?? level?.Game, ObjectId),
            OperationDetails.Field(ModificationField),
            Action == KeyframeAction.Move
                ? OperationDetails.FrameMove(SourceFrame, Frame)
                : OperationDetails.Frame(Frame));

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var scope = TargetScope ?? level.Game;
            var obj = (TObject)scope.GetObject(ObjectId);
            var framerate = level.Settings.Fps;
            // A keyframe edit inside a Prefab template has no LevelState entry of its own to touch
            // (only a placement's MATERIALIZED copy is ever added to LevelState) - the change reaches
            // the canvas via PrefabMaterializer.Resync instead (see EditorExtensions).
            var syncLevelState = scope == level.Game;
            var keyframes = GetKeyframes(obj);
            _refused = false;
            _moveSkipped = false;

            switch (Action)
            {
                case KeyframeAction.Add:
                    if (FindIndexByFrame(keyframes, Frame) >= 0)
                    {
                        Refuse($"object {ObjectId.value} already has a keyframe on frame {Frame}");
                        break;
                    }

                    InsertKeyframe(obj, framerate, Frame, BuildNewKeyframe(obj, Frame), syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    if (FindIndexByFrame(keyframes, Frame) < 0)
                    {
                        Refuse($"object {ObjectId.value} has no keyframe on frame {Frame}");
                        break;
                    }

                    _removedCache = RemoveKeyframe(obj, Frame, syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    // The target frame holds a DIFFERENT keyframe: two at one Frame break FindIndexByFrame's
                    // binary search and leave two indistinguishable native entries. No-op instead.
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(keyframes, Frame) >= 0;
                    if (_moveSkipped) break;

                    if (FindIndexByFrame(keyframes, SourceFrame) < 0)
                    {
                        Refuse($"object {ObjectId.value} has no keyframe on frame {SourceFrame}");
                        break;
                    }

                    var moved = RemoveKeyframe(obj, SourceFrame, syncLevelState, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(obj, framerate, Frame, moved, syncLevelState, ref levelState);
                    break;
                }
            }

            if (WasRefused) return; // nothing changed: no override to record, no verdict to resync

            RecordModification(level, obj);
            if (ResyncsShaderVerdict && syncLevelState) ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            if (WasRefused) return; // Redo wrote nothing - mirror that no-op here

            var scope = TargetScope ?? level.Game;
            var obj = (TObject)scope.GetObject(ObjectId);
            var framerate = level.Settings.Fps;
            var syncLevelState = scope == level.Game;

            switch (Action)
            {
                case KeyframeAction.Add:
                    RemoveKeyframe(obj, Frame, syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    InsertKeyframe(obj, framerate, Frame, _removedCache, syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    var moved = RemoveKeyframe(obj, Frame, syncLevelState, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(obj, framerate, SourceFrame, moved, syncLevelState, ref levelState);
                    break;
                }
            }

            RevertModification();
            if (ResyncsShaderVerdict && syncLevelState) ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }

        // Whole-track override, not per-keyframe: records the FULL list after the edit (see
        // ModificationField).
        private void RecordModification(Level level, TObject obj)
        {
            if (ModificationField == ModificationFields.None)
            {
                _modifiedPlacement = null;
                return;
            }
            ModificationRecorder.Record(TargetScope ?? level.Game, ObjectId, ModificationField, GetKeyframes(obj).CopyList(),
                out _modifiedPlacement, out _modifiedKey, out _cachedModification);
        }
        private void RevertModification() => ModificationRecorder.Revert(_modifiedPlacement, _modifiedKey, _cachedModification);

        private void Refuse(string reason)
        {
            _refused = true;
            BHLogger.LogWarning($"{OperationNameKey} refused: {reason}");
        }

        // ==================== shared sorted List<TKeyframe> + native group primitives ====================

        private void InsertKeyframe(TObject obj, int framerate, int frame, TKeyframe keyframe, bool syncLevelState, ref LevelState levelState)
        {
            var list = GetKeyframes(obj);
            var index = FindInsertIndex(list, frame);
            list.Insert(index, keyframe);
            if (syncLevelState) InsertState(ref levelState, index, ToState(keyframe, framerate));
        }
        private TKeyframe RemoveKeyframe(TObject obj, int frame, bool syncLevelState, ref LevelState levelState)
        {
            var list = GetKeyframes(obj);
            var index = FindIndexByFrame(list, frame);
            var removed = list[index];
            list.RemoveAt(index);
            if (syncLevelState) RemoveState(ref levelState, index);
            return removed;
        }

        // NativeListedHashMap has no "insert at index": append, then shift the elements in between with
        // SetElement. Never SetSlice/SetRange: SetRange APPENDS its span, doubling Length and leaving a
        // garbage tail. Docs/Architecture/LEVEL_OPERATIONS.md
        private void InsertState(ref LevelState levelState, int index, TKeyState state)
        {
            var group = GetGroup(ref levelState);
            if (!group.ContainsKey(ObjectId))
                group.AddRange(ObjectId);

            group.Add(ObjectId, state);
            group.TryGetLength(ObjectId, out var length);
            var lastIndex = length - 1;
            if (index == lastIndex) return;

            var moving = group.GetElement(ObjectId, lastIndex);
            for (var i = lastIndex; i > index; i--)
                group.SetElement(ObjectId, i, group.GetElement(ObjectId, i - 1));
            group.SetElement(ObjectId, index, moving);
        }
        // NativeListedHashMap.RemoveAt already removes one element while preserving order.
        private void RemoveState(ref LevelState levelState, int index)
        {
            var group = GetGroup(ref levelState);
            group.RemoveAt(ObjectId, index);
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

        protected abstract List<TKeyframe> GetKeyframes(TObject obj);
        protected abstract NativeListedHashMap<ObjectId, TKeyState> GetGroup(ref LevelState levelState);
        protected abstract TKeyState ToState(TKeyframe keyframe, int framerate);
        /// <summary> New keyframe's value = nearest existing neighbor's value, or - on an empty track -
        /// whatever that field reads as when nothing is authored, which for every track but Size is
        /// BH.Shared.defaults.xxx. Size is the exception and says why in OpKeySize. </summary>
        protected abstract TKeyframe BuildNewKeyframe(TObject obj, int frame);
    }
}
