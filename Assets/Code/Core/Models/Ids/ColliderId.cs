using System;
using System.Runtime.CompilerServices;
using BH.SDK.Models.Objects;

namespace BH.Core.Models.Ids
{
    public struct ColliderId : IEquatable<ColliderId>
    {
        public int Value;

        public ColliderId(int value)
        {
            Value = value;
        }
        public ColliderId(TextureObject texObj)
        {
            Value = texObj.Collider ? texObj.ColliderId : InvalidValue;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid() => Value != InvalidValue;
        
        public const int InvalidValue = int.MaxValue;
        public static readonly ColliderId Invalid = new(InvalidValue);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(ColliderId other) => Value == other.Value;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is ColliderId other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => Value;

        public override string ToString() => $"{nameof(ColliderId)}: {Value}";
    }
}