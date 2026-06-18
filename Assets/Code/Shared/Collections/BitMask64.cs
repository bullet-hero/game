using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Mathematics;

namespace BH.Shared.Collections
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct BitMask64
    {
        private ulong _data;
        
        public const int ByteSize = 8;
        public const int Length = 62;
        public const int AllowMultipleIndex = 62;
        public const int AllowEmptyIndex = 63;
        
        public const ulong ConstOne = 1UL;
        public const ulong ConstAll = ulong.MaxValue;
        public const ulong ConstNone = ulong.MinValue;
        public const ulong ConstValueMask = (ConstOne << Length) - ConstOne; // 0x3FFFFFFFFFFFFFFF
        public const ulong ConstFlagMask = ~ConstValueMask;                  // 0xC000000000000000
        
        public ulong RawData
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => _data;
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => _data = value;
        }
        public ulong Value
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetValue(_data);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                var candidate = GetValue(value) | GetFlags(_data);
                if (IsValid(candidate)) _data = candidate;
            }
        }
        public ulong Flags
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetFlags(_data);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set
            {
                var candidate = GetValue(_data) | GetFlags(value);
                if (IsValid(candidate)) _data = candidate;
            }
        }
        public bool AllowMultiple
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetBit(_data, AllowMultipleIndex);
        }
        public bool AllowEmpty
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetBit(_data, AllowEmptyIndex);
        }
        
        public BitMask64(ulong value, ulong flags)
        {
            _data = Combine(value, flags);
        }
        public BitMask64(bool allowMultiple = false, bool allowEmpty = false)
        {
            _data = FixValueForConstruct(ConstNone, allowMultiple, allowEmpty);
        }
        public BitMask64(ulong value, bool allowMultiple = false, bool allowEmpty = false)
        {
            _data = FixValueForConstruct(value, allowMultiple, allowEmpty);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool Get(int index)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            return GetBit(_data, index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(int index, bool value)
        {
#if ENABLE_UNITY_COLLECTIONS_CHECKS
            CheckIndex(index);
#endif
            var candidate = SetBit(_data, index, value);
            candidate = FixValueForSet(candidate, index, value);
            if (IsValid(candidate)) _data = candidate;
        }
        
        // ---------- static ----------

        /// <summary>
        /// Returns the number of set bits in the 62-bit data portion.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int Count() => math.countbits(GetValue(_data));
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong GetValue(ulong data) => data & ConstValueMask;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong GetFlags(ulong data) => data & ConstFlagMask;
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong Combine(ulong value, ulong flags) => value | flags;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong GetFlags(bool allowMultiple, bool allowEmpty)
        {
            var data = ConstNone;
            if (allowMultiple) data |= ConstOne << AllowMultipleIndex;
            if (allowEmpty) data |= ConstOne << AllowEmptyIndex;
            return data;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool GetBit(ulong data, int index)
        {
            return ((data >> index) & ConstOne) == ConstOne;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ulong SetBit(ulong data, int index, bool value)
        {
            return value ? data | (ConstOne << index) : data & ~(ConstOne << index);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BitMask64 GetDisableMask(BitMask64 prev, BitMask64 next)
        {
            var value = prev.RawData & ~next.RawData;
            return new BitMask64(value, prev.RawData);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BitMask64 GetEnableMask(BitMask64 prev, BitMask64 next)
        {
            var value = ~prev.RawData & next.RawData;
            return new BitMask64(value, prev.RawData);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(ulong data)
        {
            var allowMultiple = GetBit(data, AllowMultipleIndex);
            var allowEmpty = GetBit(data, AllowEmptyIndex);
            var value = GetValue(data);

            if (!allowMultiple && math.countbits(value) > 1) return false;
            if (!allowEmpty && math.countbits(value) == 0) return false;
            return true;
        }
        
        // ---------- private ----------
        
        private static ulong FixValueForConstruct(ulong data, bool allowMultiple, bool allowEmpty)
        {
            var value = GetValue(data);
            var flags = GetFlags(allowMultiple, allowEmpty);

            if (!allowEmpty && math.countbits(value) == 0)
            {
                // Force at least one bit set (bit 0 by default)
                value = ConstOne;
            }
            if (!allowMultiple && math.countbits(value) > 1)
            {
                // Keep only the lowest set bit
                value &= ~value + 1; // isolate the lowest set bit
            }
            return value | flags;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static ulong FixValueForSet(ulong data, int index, bool value)
        {
            var allowMultiple = GetBit(data, AllowMultipleIndex);
            if (value && !allowMultiple)
                data = GetFlags(data) | (ConstOne << index);
            return data;
        }

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CheckIndex(int index)
        {
            if (index is < 0 or >= Length)
                throw new IndexOutOfRangeException($"Index {index} out of range [0, {Length - 1}]");
        }
#endif
    }
}