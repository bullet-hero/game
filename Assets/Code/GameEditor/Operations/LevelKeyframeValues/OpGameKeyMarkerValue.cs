using System.Collections.Generic;
using BH.Core;
using BH.GameEditor.Base;
using BH.SDK.Models;
using BH.SDK.Models.Events;
using BH.SDK.Models.Interfaces;
using BH.SDK.Rules;

namespace BH.GameEditor.Operations.LevelKeyframeValues
{
    /// <summary>
    /// In-place value edit for GameEvents.Markers - the one EventsTimelineView track that doesn't
    /// fit LevelKeyframeValueOperation&lt;,&gt;, because Markers never make it into LevelState at all
    /// (editor-only data, see GameEvents.Markers' own doc comment and OpGameKeyMarker's structural
    /// counterpart). Just swaps the list entry at Frame - no LevelState/TKeyState side at all.
    /// </summary>
    public class OpGameKeyMarkerValue : LevelEditorOperation, ILevelKeyframeValueOperation
    {
        public int Frame;
        public Marker NewMarker;

        private Marker _previousMarker;

        public void Init(int frame, Marker newMarker)
        {
            Frame = frame;
            NewMarker = newMarker;
        }
        void ILevelKeyframeValueOperation.Init(int frame, IFrame newKeyframe) => Init(frame, (Marker)newKeyframe);
        public override void Reset()
        {
            Frame = FrameRules.NoFrame;
            NewMarker = null;
            _previousMarker = null;
        }

        public override string OperationNameKey => "op_keyframe_edit";

        public override void Redo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(NewMarker, level);
        public override void Undo(Level level, LevelMeta meta, ref LevelState levelState) => Apply(_previousMarker, level);

        private void Apply(Marker marker, Level level)
        {
            var list = level.Game.Events.Markers;
            var index = FindIndexByFrame(list, Frame);

            _previousMarker = list[index];
            list[index] = marker;
        }

        // Same shape as LevelKeyframeValueOperation<,>'s own copy - see that class for the rationale.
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
    }
}
