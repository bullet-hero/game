using BH.GameEditor.Base;
using BH.SDK.Models.Events;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> Tempo of one beat segment. Where its beats land is derived from this every time it
    /// is asked (BeatMath), so nothing else has to be rewritten alongside it. </summary>
    public class OpLevelBeatBpm : BeatSegmentOperation<float>
    {
        public override string OperationNameKey => "op_level_beat_bpm";

        protected override float GetValue(BeatSegment segment) => segment.BPM;
        protected override void SetValue(BeatSegment segment, float value) => segment.BPM = value;
    }
}
