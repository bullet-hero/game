using System.Collections.Generic;
using BH.Core;
using BH.Core.Models.Interfaces;
using BH.SDK.Models;
using BH.SDK.Models.Interfaces;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.Shared.Collections;
using Unity.Collections;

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
    }

    /// <summary>
    /// Shared Add/Remove/Move logic for a single keyframe on one track of one object. Leaf
    /// classes (Assets/Code/GameEditor/Operations/Keyframes/*.cs) only wire the 4 abstract
    /// accessors below - everything else (sorted insert/remove on both the SDK's List&lt;TKeyframe&gt;
    /// and the runtime NativeListedHashMap&lt;ObjectId,TKeyState&gt;, nearest-neighbor search, Undo
    /// caching) lives here once.
    ///
    /// TKeyframe is constrained to IKeyframe (not the Keyframe base class) because
    /// TextureObject.Colors is List&lt;IColor4X4Key&gt; - an interface list, not a List of a
    /// concrete Keyframe subclass.
    /// </summary>
    public abstract class KeyframeOperation<TObject, TKeyframe, TKeyState> : LevelEditorOperation, IKeyframeOperation
        where TObject : RectObject
        where TKeyframe : class, IKeyframe
        where TKeyState : unmanaged, IKeyframeState
    {
        public ObjectId ObjectId;
        public KeyframeAction Action;
        /// <summary> Add/Remove: target frame. Move: the NEW frame. </summary>
        public int Frame;
        /// <summary> Move only: the OLD frame. </summary>
        public int SourceFrame;

        private TKeyframe _removedCache; // Remove: the removed keyframe, needed to re-insert on Undo.

        public void InitAdd(ObjectId objectId, int frame)
        {
            ObjectId = objectId;
            Action = KeyframeAction.Add;
            Frame = frame;
            SourceFrame = 0;
        }
        public void InitRemove(ObjectId objectId, int frame)
        {
            ObjectId = objectId;
            Action = KeyframeAction.Remove;
            Frame = frame;
            SourceFrame = 0;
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
            Frame = 0;
            SourceFrame = 0;
            _removedCache = null;
        }

        public override string OperationNameKey => Action switch
        {
            KeyframeAction.Add => "op_keyframe_add",
            KeyframeAction.Remove => "op_keyframe_remove",
            KeyframeAction.Move => "op_keyframe_move",
            _ => "op_keyframe_add",
        };

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TObject)level.Game.Objects[ObjectId];
            var framerate = level.Settings.Framerate;

            switch (Action)
            {
                case KeyframeAction.Add:
                    InsertKeyframe(obj, framerate, Frame, BuildNewKeyframe(obj, Frame), ref levelState);
                    break;
                case KeyframeAction.Remove:
                    _removedCache = RemoveKeyframe(obj, Frame, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    var moved = RemoveKeyframe(obj, SourceFrame, ref levelState);
                    moved.Frame = Frame;
                    InsertKeyframe(obj, framerate, Frame, moved, ref levelState);
                    break;
                }
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            var obj = (TObject)level.Game.Objects[ObjectId];
            var framerate = level.Settings.Framerate;

            switch (Action)
            {
                case KeyframeAction.Add:
                    RemoveKeyframe(obj, Frame, ref levelState);
                    break;
                case KeyframeAction.Remove:
                    InsertKeyframe(obj, framerate, Frame, _removedCache, ref levelState);
                    break;
                case KeyframeAction.Move:
                {
                    var moved = RemoveKeyframe(obj, Frame, ref levelState);
                    moved.Frame = SourceFrame;
                    InsertKeyframe(obj, framerate, SourceFrame, moved, ref levelState);
                    break;
                }
            }
        }

        // ==================== shared sorted List<TKeyframe> + native group primitives ====================

        private void InsertKeyframe(TObject obj, int framerate, int frame, TKeyframe keyframe, ref LevelState levelState)
        {
            var list = GetKeyframes(obj);
            var index = FindInsertIndex(list, frame);
            list.Insert(index, keyframe);
            InsertState(ref levelState, index, ToState(keyframe, framerate));
        }
        private TKeyframe RemoveKeyframe(TObject obj, int frame, ref LevelState levelState)
        {
            var list = GetKeyframes(obj);
            var index = FindIndexByFrame(list, frame);
            var removed = list[index];
            list.RemoveAt(index);
            RemoveState(ref levelState, index);
            return removed;
        }

        // NativeListedHashMap has no "insert at index" - append (grows the sublist by one,
        // unsorted) then, unless the appended element already landed at the end, read the
        // whole slice out, shift into place and write the same-length range back via SetSlice.
        private void InsertState(ref LevelState levelState, int index, TKeyState state)
        {
            var group = GetGroup(ref levelState);
            if (!group.ContainsKey(ObjectId))
                group.AddRange(ObjectId);

            group.Add(ObjectId, state);
            group.TryGetLength(ObjectId, out var length);
            var lastIndex = length - 1;
            if (index == lastIndex) return;

            group.TryGetSlice(ObjectId, out var slice);
            var buffer = new NativeArray<TKeyState>(length, Allocator.Temp);
            for (var i = 0; i < length; i++)
                buffer[i] = slice[i];

            var moving = buffer[lastIndex];
            for (var i = lastIndex; i > index; i--)
                buffer[i] = buffer[i - 1];
            buffer[index] = moving;

            group.SetSlice(ObjectId, new NativeSlice<TKeyState>(buffer));
            buffer.Dispose();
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
        /// <summary> New keyframe's value = nearest existing neighbor's value, or BH.Shared.defaults.xxx if the track is empty. </summary>
        protected abstract TKeyframe BuildNewKeyframe(TObject obj, int frame);
    }
}
