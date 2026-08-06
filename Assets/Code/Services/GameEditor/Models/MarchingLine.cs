using BH.SDK.Models.Primitives;
using BH.Shared.Primitives;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// One marching-ants line as MarchingLinesPool stores it: the dash slots it owns plus every
    /// input MarchingDashesJob needs to rebuild that line's dash geometry on a worker thread. The
    /// per-frame main-thread cost of a line is one write of this struct - the per-dash expansion
    /// happens in the job.
    /// </summary>
    public struct MarchingLine
    {
        /// <summary> Slots in MarchingLinesPool's dash allocator; invalid on a free table row. </summary>
        public SegmentHandle Segment;
        public ObjectId ParentId;

        public float2 PointA;
        public float2 PointB;
        public float Thickness;
        public float StepLength;

        /// <summary> Fractional slide within the current dash cell, see MarchingLinesPool.CurrentOffset. </summary>
        public float Offset;
        /// <summary> Whole cells crawled so far - decides which end of the A/B alternation a dash index lands on. </summary>
        public int PhaseStep;

        public float4 ColorA;
        public float4 ColorB;

        /// <summary> Layer shared by every dash of this line, so they never clip into a DIFFERENT line's dashes. </summary>
        public float Layer;

        public bool IsAlive => Segment.IsValid;
    }
}
