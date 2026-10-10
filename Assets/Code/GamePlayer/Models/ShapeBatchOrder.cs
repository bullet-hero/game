using System;

namespace BH.GamePlayer.Models
{
    // Entities Graphics merges draws only of the same material AND mesh inside one chunk, and indices fill
    // chunks in order: arrival order mixes the meshes (968 draws for 1000 shapes), sorted keys instance. One
    // long keeps the sort a single 64-bit compare; material is the high half (the costlier switch).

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
