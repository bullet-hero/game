using System;
using System.Runtime.CompilerServices;
using BH.SDK.Models.Interfaces.Primitives;

namespace BH.Core.Models.Primitives
{
    [Serializable]
    public struct ResourceId : IEquatable<ResourceId>, IPrimitiveInt
    {
        public int value;
        int IPrimitiveInt.Value => value;

        public ResourceId(int value)
        {
            this.value = value;
        }
        public void Reset()
        {
            value = NullValue;
        }

        // Runtime-only temporary identifier, not saved to the level file (unlike SDK's TypedResourceId).
        // Exists in (0, int.MaxValue), can't be negative, 0 is undefined (means null).
        // Reassigned every runtime, used wherever a loaded resource needs a cheap lookup key.

        public const int NullValue = 0;
        public const int MinValueCounter = 1;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid() => value >= MinValueCounter;
        
        public static readonly ResourceId Null = new(NullValue);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(ResourceId a, ResourceId b) => a.value == b.value;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(ResourceId a, ResourceId b) => a.value != b.value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(ResourceId other) => value == other.value;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is ResourceId other && Equals(other);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override string ToString() => $"{nameof(ResourceId)}={value}";
    }
}