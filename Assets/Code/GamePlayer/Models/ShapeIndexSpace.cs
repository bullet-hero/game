
namespace BH.GamePlayer.Models
{
    // One dense index space holds both shape pools, partitioned rather than shared: opaque slots
    // occupy [0, OpaqueCapacity) and transparent ones [OpaqueCapacity, TotalCapacity). The split is
    // forced by Entities Graphics - the transparent prototype carries DepthSorted_Tag and the opaque
    // one must not, an archetype is fixed when its prototype is created, and moving an entity between
    // archetypes at runtime is a structural change. Picking an index is therefore how an object picks
    // a pool, and it can only happen while the frame is being built.
    //
    // The trap this type exists to close: there is no single [0, count) loop over shapes any more, and
    // writing one is silent. A collision pass that keeps the old loop covers the opaque range only, so
    // every transparent object quietly stops being collidable - no error, no log, the player simply
    // walks through bullets. Anything iterating shapes goes through IsLive or the two ranges.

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
