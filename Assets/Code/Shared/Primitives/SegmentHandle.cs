using System;
using Unity.IL2CPP.CompilerServices;

namespace BH.Shared.Primitives
{
    // Bare (offset, length) reference into some external buffer - modeled after NativeSlice /
    // ArraySegment but reduced to just the two numbers. Carries no pointer and does no
    // dereferencing itself; the owner of the buffer (e.g. NativeBlockAllocator) is the only thing
    // that knows how to turn this back into actual data, which is what keeps it valid across any
    // reallocation of that buffer.
    [Il2CppSetOption(Option.NullChecks, false)]
    [Il2CppSetOption(Option.ArrayBoundsChecks, false)]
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
