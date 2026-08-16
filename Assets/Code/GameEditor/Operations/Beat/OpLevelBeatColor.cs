using BH.GameEditor.Base;
using BH.SDK.Models.Events;
using BH.SDK.Models.Values;

namespace BH.GameEditor.Operations.Beat
{
    /// <summary> The segment's editor color. A concrete Color4Value like Marker's, not a themeable
    /// IColor4 - an annotation has nothing to do with the level's theme. </summary>
    public class OpLevelBeatColor : BeatSegmentOperation<Color4Value>
    {
        public override string OperationNameKey => "op_level_beat_color";

        // Copied on both sides: the value handed in comes from a colour picker that keeps editing
        // its own instance, and the cached one has to survive the segment being edited again.
        protected override Color4Value GetValue(BeatSegment segment) => segment.Color4?.Copy();
        protected override void SetValue(BeatSegment segment, Color4Value value) =>
            segment.Color4 = value?.Copy() ?? new Color4Value();
    }
}
