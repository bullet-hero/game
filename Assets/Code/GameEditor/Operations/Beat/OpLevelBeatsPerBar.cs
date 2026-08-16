using BH.GameEditor.Base;
using BH.SDK.Models.Events;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> How the grid is grouped into bars. Changes which beats read as downbeats and nothing
    /// else - never where a beat falls. </summary>
    public class OpLevelBeatsPerBar : BeatSegmentOperation<int>
    {
        public override string OperationNameKey => "op_level_beat_beats_per_bar";

        protected override int GetValue(BeatSegment segment) => segment.BeatsPerBar;
        protected override void SetValue(BeatSegment segment, int value) => segment.BeatsPerBar = value;
    }
}
