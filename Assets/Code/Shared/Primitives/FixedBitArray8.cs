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
    public struct FixedBitArray8 : IEquatable<FixedBitArray8>
    {
        [SerializeField] private byte _data;
        
        public const int ByteSize = 1;
        public const int Length = ByteSize * 8;
        
        private const byte ConstAllValue = 0xFF;
        private const byte ConstOneValue = 1;
        private const byte ConstNoneValue = 0;
        
        public static readonly FixedBitArray8 ConstAll = new(ConstAllValue);
        public static readonly FixedBitArray8 ConstOne = new(ConstOneValue);
        public static readonly FixedBitArray8 ConstNone = new(ConstNoneValue);
        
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
        
        public static implicit operator byte(FixedBitArray8 mask) => mask.Value;
        public static implicit operator FixedBitArray8(byte value) => new(value);
        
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
            // Корректно даже при знаковом расширении при промоушене byte->int:
            // финальное "& 1" всегда изолирует нужный бит независимо от знаковых
            // единиц, "дозаполненных" сверху при арифметическом сдвиге.
            return ((_data >> index) & ConstOneValue) == ConstOneValue;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, bool value)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            if (value)
                _data |= (byte)(ConstOneValue << index);
            else
                _data &= (byte)~(ConstOneValue << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetTrue(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data |= (byte)(ConstOneValue << index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetFalse(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            _data &= (byte)~(ConstOneValue << index);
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

        
        // Прежняя реализация через "сдвигай, пока не станет ConstNoneValue" на byte
        // могла зависнуть навсегда: арифметический (знаковый) сдвиг промоутированного
        // в int byte никогда не достигает 0 для отрицательных значений. Простой обход
        // по Length позиций через Get() полностью устраняет и это, и баг с EnumerateFalse.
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
            private FixedBitArray8 _value;
            private int _index;
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public Enumerator(FixedBitArray8 value)
            {
                _value = value;
                _index = -1;
            }
        
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            public bool MoveNext() => ++_index < Length; // было _index++ (пост-инкремент)
        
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
            if (index is < 0 or >= Length)
                throw new IndexOutOfRangeException($"Index {index} out of range [0, {Length - 1}]");
        }
#endif
    }
}