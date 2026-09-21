using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Shared.Collections;
using BH.SDK.Rules;

namespace BH.GameEditor.Base
{
    public enum KeyframeAction : byte { Add, Remove, Move }

    /// <summary>
    /// Non-generic surface of KeyframeOperation&lt;,,&gt; - lets callers (LocalTimelineView) Init
    /// whichever concrete OpKeyXxx a track maps to without needing its exact closed generic type,
    /// only its System.Type (for OperationPool.Get(Type)) and this interface.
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
    /// Shared Add/Remove/Move logic for a single keyframe on one track of one object. Leaf
    /// classes (Assets/Code/GameEditor/Operations/Keyframes/*.cs) only wire the 4 abstract
    /// accessors below - everything else (sorted insert/remove on both the SDK's List&lt;TKeyframe&gt;
    /// and the runtime NativeListedHashMap&lt;ObjectId,TKeyState&gt;, nearest-neighbor search, Undo
    /// caching) lives here once.
    ///
    /// TKeyframe is constrained to IKeyframe (not the Keyframe base class) because
    /// ShapeObject.Colors is List&lt;IColor4X4Key&gt; - an interface list, not a List of a
    /// concrete Keyframe subclass.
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
        // Move only: true when Redo found Frame already occupied by a DIFFERENT keyframe and skipped
        // the move entirely (tracks must keep unique frames - RuleCollectionUnique) - Undo mirrors
        // this no-op so Redo/Undo stay symmetric instead of Undo trying to move something that
        // Redo never actually touched.
        private bool _moveSkipped;
        public bool MoveSkipped => _moveSkipped;

        // The track's own ModificationFields id (Positions/Rotations/...) - see
        // EditObjectOperation's own doc comment on ModificationField/RecordModification for the
        // full reasoning. Unlike EditObjectOperation's scalar fields, the recorded Value here is
        // the WHOLE current keyframe list (a track-level override, not a per-keyframe one) - see
        // this class's own RecordModification. The key CAN address one keyframe now; a structural
        // edit still records the track whole, because Add/Remove/Move changes which elements exist.
        protected virtual int ModificationField => ModificationFields.None;

        // Opt-in exactly like ModificationField above: a track whose keyframes can move a
        // ShapeObject's Auto shader verdict says so here. Structural edits matter as much as value
        // edits do - a UV track flips the verdict by merely becoming non-empty, so adding the first
        // key or removing the last one is the whole change. See ShapeVerdictResync.
        //
        // Honoured only under syncLevelState, i.e. never for an edit pinned to a Prefab template:
        // ObjectId numbering is scope-relative, so a template-inner id can collide with an unrelated
        // level object's, and resyncing then overwrites that object's verdict from the wrong source.
        // PrefabMaterializer.Resync is what carries a template edit to the canvas.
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

            switch (Action)
            {
                case KeyframeAction.Add:
                    InsertKeyframe(obj, framerate, Frame, BuildNewKeyframe(obj, Frame), syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    _removedCache = RemoveKeyframe(obj, Frame, syncLevelState, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    // Target frame already holds a different keyframe - moving here would leave
                    // two keyframes at the same Frame, which corrupts every index-based lookup
                    // downstream (FindIndexByFrame's binary search assumes strict ordering/uniqueness,
                    // and the native NativeFlattenedList slice ends up with two entries no read path
                    // can tell apart), eventually reading a garbage/never-written TKeyState. No-op instead.
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(GetKeyframes(obj), Frame) >= 0;
                    if (_moveSkipped) break;

                    var moved = RemoveKeyframe(obj, SourceFrame, syncLevelState, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(obj, framerate, Frame, moved, syncLevelState, ref levelState);
                    break;
                }
            }

            RecordModification(level, obj);
            if (ResyncsShaderVerdict && syncLevelState) ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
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
                    if (_moveSkipped) break; // Redo never moved anything - mirror that no-op here

                    var moved = RemoveKeyframe(obj, Frame, syncLevelState, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(obj, framerate, SourceFrame, moved, syncLevelState, ref levelState);
                    break;
                }
            }

            RevertModification();
            if (ResyncsShaderVerdict && syncLevelState) ShapeVerdictResync.Resync(level.Game, ObjectId, ref levelState);
        }

        // A whole-track override, not per-keyframe (see this class's own ModificationField doc
        // comment) - always records the FULL current list post-edit, mirroring
        // EditObjectOperation.RecordModification's "capture what was there right before this
        // specific application" semantics but at track granularity.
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

        // NativeListedHashMap has no "insert at index" - append (grows the sublist by one,
        // unsorted) then, unless the appended element already landed at the end, shift the
        // in-between elements right by one slot via per-element SetElement writes.
        //
        // NOTE: this deliberately does NOT use group.SetSlice/SetRange to write the shifted
        // result back - NativeFlattenedList.SetRange's Resize(listIndex, oldLength + span.Length)
        // GROWS the sublist by the written span's length on top of its CURRENT length (append
        // semantics), it does not overwrite the existing length in place. Since group.Add just
        // above already grew the sublist to its correct final length, calling SetSlice with a
        // same-length span here would silently double the sublist's Length again and leave the
        // new tail half as uninitialized/garbage TKeyState data - exactly the kind of corruption
        // that surfaced later as a garbage `type` field / ArgumentOutOfRangeException in
        // StateValuesExtensions.GetFloat2 once a later Remove exposed the bogus trailing entries.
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
