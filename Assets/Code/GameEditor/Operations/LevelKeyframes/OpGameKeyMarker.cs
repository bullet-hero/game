using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.LevelKeyframes
{
    /// <summary>
    /// Structural Add/Remove/Move for GameEvents.Markers - the one EventsTimelineView track that
    /// doesn't fit LevelKeyframeOperation&lt;,&gt;, because Markers never make it into LevelState at
    /// all (editor-only data, see GameEvents.Markers' own doc comment) - there's no TKeyState/
    /// NativeSortedList group to keep in lockstep with the SDK List&lt;Marker&gt;, just the list
    /// itself. Implements ILevelKeyframeOperation directly (same shape as
    /// LevelKeyframeOperation&lt;,&gt;'s own Init*/MoveSkipped) so callers can treat every
    /// EventsTimelineView track uniformly through LevelKeyOperationTypes, without a special case
    /// for this one.
    /// </summary>
    public class OpGameKeyMarker : LevelEditorOperation, ILevelKeyframeOperation
    {
        public KeyframeAction Action;
        public int Frame;
        public int SourceFrame;

        private Marker _removedCache;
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

        public override string OperationNameKey => Action switch
        {
            KeyframeAction.Add => "op_keyframe_add",
            KeyframeAction.Remove => "op_keyframe_remove",
            KeyframeAction.Move => "op_keyframe_move",
            _ => "op_keyframe_add",
        };

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            switch (Action)
            {
                case KeyframeAction.Add:
                    InsertMarker(level, Frame, BuildNewMarker(level, Frame));
                    break;
                case KeyframeAction.Remove:
                    _removedCache = RemoveMarker(level, Frame);
                    break;
                case KeyframeAction.Move:
                {
                    _moveSkipped = SourceFrame != Frame && FindIndexByFrame(level.Game.Events.Markers, Frame) >= 0;
                    if (_moveSkipped) break;

                    var moved = RemoveMarker(level, SourceFrame);
                    moved.Frame = Frame;
                    InsertMarker(level, Frame, moved);
                    break;
                }
            }
        }
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState)
        {
            switch (Action)
            {
                case KeyframeAction.Add:
                    RemoveMarker(level, Frame);
                    break;
                case KeyframeAction.Remove:
                    InsertMarker(level, Frame, _removedCache);
                    break;
                case KeyframeAction.Move:
                {
                    if (_moveSkipped) break;

                    var moved = RemoveMarker(level, Frame);
                    moved.Frame = SourceFrame;
                    InsertMarker(level, SourceFrame, moved);
                    break;
                }
            }
        }

        private static void InsertMarker(Level level, int frame, Marker marker)
        {
            var list = level.Game.Events.Markers;
            list.Insert(FindInsertIndex(list, frame), marker);
        }
        private static Marker RemoveMarker(Level level, int frame)
        {
            var list = level.Game.Events.Markers;
            var index = FindIndexByFrame(list, frame);
            var removed = list[index];
            list.RemoveAt(index);
            return removed;
        }
        private static Marker BuildNewMarker(Level level, int frame)
        {
            var nearest = FindNearest(level.Game.Events.Markers, frame);
            var marker = nearest != null ? nearest.Copy() : new Marker();
            marker.Frame = frame;
            return marker;
        }

        // Same shape as LevelKeyframeOperation<,>'s own copies - see that class for the detailed
        // rationale. Duplicated rather than shared since this is the hierarchy's only non-generic
        // (no TKeyState) member.
        private static int FindIndexByFrame(List<Marker> list, int frame)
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
        private static int FindInsertIndex(List<Marker> list, int frame)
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
        private static Marker FindNearest(List<Marker> list, int frame)
        {
            if (list.Count == 0) return null;

            var insertIndex = FindInsertIndex(list, frame);
            if (insertIndex == 0) return list[0];
            if (insertIndex == list.Count) return list[^1];

            var before = list[insertIndex - 1];
            var after = list[insertIndex];
            return frame - before.Frame <= after.Frame - frame ? before : after;
        }
    }
}
