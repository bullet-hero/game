
namespace BH.GamePlayer.Models
{
    // Both shape pools in one PARTITIONED index space: opaque [0, OpaqueCapacity), transparent
    // [OpaqueCapacity, TotalCapacity) - an archetype is fixed at prototype creation. No single [0, count)
    // loop: one over the opaque range silently makes transparent objects uncollidable. Use IsLive.

    /// <summary>
    /// The partition of the shared shape index space into an opaque and a transparent pool. Plain
    /// blittable data so a job can carry it.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public readonly struct ShapeIndexSpace
    {
        /// <summary> One past the last live opaque slot. </summary>
        public readonly int OpaqueEnd;
        /// <summary> First index belonging to the transparent pool, live or not. </summary>
        public readonly int TransparentBase;
        /// <summary> One past the last live transparent slot. </summary>
        public readonly int TransparentEnd;

        public ShapeIndexSpace(int opaqueEnd, int transparentBase, int transparentEnd)
        {
            OpaqueEnd = opaqueEnd;
            TransparentBase = transparentBase;
            TransparentEnd = transparentEnd;
        }

        /// <summary> How many slots have to be walked to visit every live one. </summary>
        public int ScheduleCount => TransparentEnd;

        /// <summary> Does this index address an object that actually exists this frame? </summary>
        public bool IsLive(int shapeIndex) => shapeIndex < OpaqueEnd
                                              || (shapeIndex >= TransparentBase && shapeIndex < TransparentEnd);

        /// <summary> Total live shapes across both pools. </summary>
        public int LiveCount => OpaqueEnd + (TransparentEnd - TransparentBase);
    }
}
