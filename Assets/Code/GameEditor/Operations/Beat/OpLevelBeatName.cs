using BH.GameEditor.Base;
using BH.SDK.Models.Events;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> The segment's label ("drop", "build"). Cosmetic - a segment is identified by where
    /// it starts, never by its name. </summary>
    public class OpLevelBeatName : BeatSegmentOperation<string>
    {
        public override string OperationNameKey => "op_level_beat_name";

        protected override string GetValue(BeatSegment segment) => segment.Name;
        protected override void SetValue(BeatSegment segment, string value) => segment.Name = value;
    }
}
