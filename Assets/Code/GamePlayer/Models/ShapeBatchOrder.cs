using System;

namespace BH.GamePlayer.Models
{
    // Entities Graphics can only merge draws that share a material AND a mesh, and only inside one
    // ECS chunk - a batch is a chunk. Render entities are created once, in index order, so a chunk
    // holds a contiguous run of dense shape indices; which OBJECT lands on which index is decided
    // per frame by BuildIdsJob. Handing indices out in arrival order therefore fills every chunk
    // with a random mix of the 80 shape meshes and leaves nothing to merge - measured at 968 draw
    // calls for 1000 shapes. Handing them out sorted by (material, mesh) turns each run of equal
    // keys into one instanced draw.
    //
    // Packing both ids into one long rather than comparing two fields is not micro-optimisation: it
    // makes the sort a single 64-bit compare, which is what keeps this affordable inside the frame
    // build. Material is the high half because a material switch is the more expensive of the two
    // for the driver, so equal materials stay adjacent even when meshes differ.

    /// <summary>
    /// One shape's place in the draw order: what it draws with, and which frame index it occupies.
    /// Sorting an array of these groups the frame's shapes into instanceable runs.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public readonly struct ShapeBatchOrder : IComparable<ShapeBatchOrder>
    {
        /// <summary> Material id in the high 32 bits, mesh id in the low 32. </summary>
        public readonly long BatchKey;

        /// <summary> Index into the frame's instance space, i.e. what the sort is actually moving. </summary>
        public readonly int FrameIndex;

        public ShapeBatchOrder(int materialId, int meshId, int frameIndex)
        {
            // Both ids come from Entities Graphics as opaque handles and may be any int, so they are
            // widened through uint - a negative id must not flip the ordering of the half above it.
            BatchKey = ((long)(uint)materialId << 32) | (uint)meshId;
            FrameIndex = frameIndex;
        }

        public int CompareTo(ShapeBatchOrder other) => BatchKey.CompareTo(other.BatchKey);
    }
}
