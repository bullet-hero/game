using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using UnityEngine;

namespace BH.Shared.Primitives
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct FixedBitArray32 : IEquatable<FixedBitArray32>
    {
        [SerializeField] private uint _data;
        
        public const int ByteSize = 4;
        public const int Length = ByteSize * 8;

        private const uint ConstAllValue = uint.MaxValue;
        private const uint ConstOneValue = 1U;
        private const uint ConstNoneValue = uint.MinValue;
        
        public static readonly FixedBitArray32 ConstAll = new(ConstAllValue);
        public static readonly FixedBitArray32 ConstOne = new(ConstOneValue);
        public static readonly FixedBitArray32 ConstNone = new(ConstNoneValue);
        
        public uint Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _data;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _data = value;
        }

        public FixedBitArray32(uint data)
        {
            _data = data;
        }
        
        public static implicit operator uint(FixedBitArray32 mask) => mask.Value;
        public static implicit operator FixedBitArray32(uint value) => new(value);
        
        public bool this[int index]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Get(index);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => Set(index, value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Get(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            return ((_data >> index) & ConstOneValue) == ConstOneValue;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, bool value)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            if (value)
                _data |= (ConstOneValue << index);
            else
                _data &= ~(ConstOneValue << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetTrue(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data |= (ConstOneValue << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetFalse(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data &= ~(ConstOneValue << index);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAll(bool value) => _data = value ? ConstAllValue : ConstNoneValue;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAllTrue() => _data = ConstAllValue;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAllFalse() => _data = ConstNoneValue;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool All() => _data == ConstAllValue;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Any() => _data != ConstNoneValue;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool None() => _data == ConstNoneValue;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void And(FixedBitArray32 other) => _data &= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Or(FixedBitArray32 other) => _data |= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Xor(FixedBitArray32 other) => _data ^= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Not() => _data = ~_data;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FixedBitArray32 other) => _data == other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is FixedBitArray32 other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => _data.GetHashCode();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(FixedBitArray32 a, FixedBitArray32 b) => a._data == b._data;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(FixedBitArray32 a, FixedBitArray32 b) => a._data != b._data;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray32 operator & (FixedBitArray32 a, FixedBitArray32 b) => new(a.Value & b.Value);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray32 operator | (FixedBitArray32 a, FixedBitArray32 b) => new(a.Value | b.Value);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray32 operator ^ (FixedBitArray32 a, FixedBitArray32 b) => new(a.Value ^ b.Value);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray32 operator ~ (FixedBitArray32 a) => new(~a.Value);

        
        public IEnumerable<int> EnumerateTrue()
        {
            for (var bitIndex = 0; bitIndex < Length; bitIndex++)
                if (Get(bitIndex))
                    yield return bitIndex;
        }
        public IEnumerable<int> EnumerateFalse()
        {
            for (var bitIndex = 0; bitIndex < Length; bitIndex++)
                if (!Get(bitIndex))
                    yield return bitIndex;
        }
        
        public Enumerator GetEnumerator() => new(this);
        
        public struct Enumerator
        {
            private FixedBitArray32 _value;
            private int _index;
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Enumerator(FixedBitArray32 value)
            {
                _value = value;
                _index = -1;
            }
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() => ++_index < Length; // было _index++ (пост-инкремент) — лишняя итерация с CurrentIndex == Length
        
            public bool CurrentBit
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => _value.Get(_index);
            }
            public int CurrentIndex
            {
                [MethodImpl(MethodImplOptions.AggressiveInlining)]
                get => _index;
            }
        }

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void CheckIndex(int index)
        {
            if (index < 0 || index >= Length)
                throw new IndexOutOfRangeException($"Index {index} out of range [0, {Length - 1}]");
        }
#endif
    }
}