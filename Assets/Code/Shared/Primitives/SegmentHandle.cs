using System;

namespace BH.Shared.Primitives
{
    // Bare (offset, length) into some external buffer; no pointer, no dereferencing. Only the buffer's
    // owner (e.g. NativeBlockAllocator) turns it back into data, which keeps it valid across reallocation.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public readonly struct SegmentHandle : IEquatable<SegmentHandle>
    {
        public readonly int Offset;
        public readonly int Length;

        public SegmentHandle(int offset, int length)
        {
            Offset = offset;
            Length = length;
        }

        public static readonly SegmentHandle Invalid = new(-1, 0);
        public bool IsValid => Offset >= 0 && Length > 0;

        public bool Equals(SegmentHandle other) => Offset == other.Offset && Length == other.Length;
        public override bool Equals(object obj) => obj is SegmentHandle other && Equals(other);
        public override int GetHashCode() => HashCode.Combine(Offset, Length);

        public override string ToString() => $"{nameof(SegmentHandle)}(Offset={Offset}, Length={Length})";
    }
}
