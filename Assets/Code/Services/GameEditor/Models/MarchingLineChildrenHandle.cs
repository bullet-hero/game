using BH.Shared.Collections;
using BH.Shared.Primitives;

namespace BH.Services.GameEditor.Models
{
    /// <summary>
    /// Pure-data handle to one marching-ants line's dash slots inside MarchingLinesPool. Holds no
    /// reference to the pool and no pointer/slice into its storage - just a SegmentHandle
    /// (offset, length), which stays valid even if the pool's backing storage grows/reallocates.
    /// Every operation on it goes through MarchingLinesPool (Create/UpdateTransform/Destroy).
    /// </summary>
    public readonly struct MarchingLineChildrenHandle
    {
        public readonly SegmentHandle Segment;

        public MarchingLineChildrenHandle(SegmentHandle segment)
        {
            Segment = segment;
        }
    }
}
