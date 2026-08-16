using BH.GameEditor.Base;
using BH.SDK.Models.Events;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> Phase of one beat segment, in fractional frames. This is also what the timeline's
    /// slip gesture commits - the span stays put and the grid inside it moves. </summary>
    public class OpLevelBeatOffset : BeatSegmentOperation<float>
    {
        public override string OperationNameKey => "op_level_beat_offset";

        protected override float GetValue(BeatSegment segment) => segment.Offset;
        protected override void SetValue(BeatSegment segment, float value) => segment.Offset = value;
    }
}
