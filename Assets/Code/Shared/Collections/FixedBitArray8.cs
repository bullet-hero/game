using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;

namespace BH.Shared.Collections
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FixedBitArray8
    {
        private byte _data;
        
        public const int ByteSize = 1;
        public const int Length = ByteSize * 8;
        
        public const byte ConstAll = byte.MaxValue;
        public const byte ConstOne = 1;
        public const byte ConstNone = byte.MinValue;
        
        public byte Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _data;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _data = value;
        }

        public FixedBitArray8(byte data)
        {
            _data = data;
        }
        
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
            return ((_data >> index) & ConstOne) == ConstOne;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, bool value)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            if (value)
                _data |= (byte)(ConstOne << index);
            else
                _data &= (byte)~(ConstOne << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetTrue(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data |= (byte)(ConstOne << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetFalse(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data &= (byte)~(ConstOne << index);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAll(bool value) => _data = value ? ConstAll : ConstNone;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAllTrue() => _data = ConstAll;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetAllFalse() => _data = ConstNone;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool All() => _data == ConstAll;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Any() => _data != ConstNone;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool None() => _data == ConstNone;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void And(FixedBitArray8 other) => _data &= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Or(FixedBitArray8 other) => _data |= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Xor(FixedBitArray8 other) => _data ^= other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Not() => _data = (byte)~_data;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Equals(FixedBitArray8 other) => _data == other._data;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override bool Equals(object obj) => obj is FixedBitArray8 other && Equals(other);
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public override int GetHashCode() => _data.GetHashCode();
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator ==(FixedBitArray8 a, FixedBitArray8 b) => a._data == b._data;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool operator !=(FixedBitArray8 a, FixedBitArray8 b) => a._data != b._data;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray8 operator & (FixedBitArray8 a, FixedBitArray8 b) => new((byte)(a.Value & b.Value));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray8 operator | (FixedBitArray8 a, FixedBitArray8 b) => new((byte)(a.Value | b.Value));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray8 operator ^ (FixedBitArray8 a, FixedBitArray8 b) => new((byte)(a.Value ^ b.Value));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static FixedBitArray8 operator ~ (FixedBitArray8 a) => new((byte)~a.Value);

        
        public IEnumerable<int> EnumerateTrue()
        {
            var value = _data;
            var bitIndex = 0;
            
            while (value != ConstNone)
            {
                if ((value & ConstOne) == ConstOne)
                    yield return bitIndex;

                bitIndex++;
                value >>= 1;
            }
        }
        public IEnumerable<int> EnumerateFalse()
        {
            var value = _data;
            var bitIndex = 0;
            
            while (value != ConstNone)
            {
                if ((value & ConstOne) == ConstNone)
                    yield return bitIndex;

                bitIndex++;
                value >>= 1;
            }
        }
        
        public Enumerator GetEnumerator() => new(this);
        
        public struct Enumerator
        {
            private FixedBitArray8 _value;
            private int _index;
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Enumerator(FixedBitArray8 value)
            {
                _value = value;
                _index = -1;
            }
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() => _index++ < Length;
        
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