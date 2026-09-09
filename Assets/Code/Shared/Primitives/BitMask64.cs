using System;
using System.Collections;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Shared.Primitives
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct BitMask64 : IEnumerable<bool>
    {
        [SerializeField] private ulong _data;
        
        public const int ByteSize = 8;
        public const int Length = 62;
        public const int AllowMultipleIndex = 62;
        public const int AllowEmptyIndex = 63;
        
        public const ulong ConstOne = 1UL;
        public const ulong ConstAll = ulong.MaxValue;
        public const ulong ConstNone = ulong.MinValue;
        public const ulong ConstValueMask = (ConstOne << Length) - ConstOne; // 0x3FFFFFFFFFFFFFFF
        public const ulong ConstFlagMask = ~ConstValueMask;                  // 0xC000000000000000
        
        /// <summary>
        /// Прямой доступ к сырым 64 битам (значение + флаги) БЕЗ какой-либо валидации
        /// или авто-коррекции (в отличие от Value/конструкторов). Используется, например,
        /// внутри GetDisableMask/GetEnableMask для построения diff-масок, которые не обязаны
        /// подчиняться инвариантам allowMultiple/allowEmpty. При прямом использовании извне
        /// ответственность за консистентность состояния лежит на вызывающем коде.
        /// </summary>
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
                var allowMultiple = GetBit(_data, AllowMultipleIndex);
                var allowEmpty = GetBit(_data, AllowEmptyIndex);
                _data = FixValueForConstruct(value, allowMultiple, allowEmpty);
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
        
        public BitMask64(ulong data)
        {
            _data = FixValueForConstruct(data);
        }
        public BitMask64(ulong value, ulong flags)
        {
            _data = FixValueForConstruct(value, flags);
        }
        public BitMask64(bool allowMultiple, bool allowEmpty)
        {
            _data = FixValueForConstruct(ConstNone, allowMultiple, allowEmpty);
        }
        public BitMask64(ulong data, bool allowMultiple, bool allowEmpty)
        {
            _data = FixValueForConstruct(data, allowMultiple, allowEmpty);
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
            var dataValue = GetValue(_data);
            var allowMultiple = GetBit(_data, AllowMultipleIndex);
            var allowEmpty = GetBit(_data, AllowEmptyIndex);
            
            dataValue = SetBit(dataValue, index, value);
            
            // fix multiple
            if (!allowMultiple && value)
                dataValue = ConstOne << index;
            
            // fix empty
            if (!allowEmpty && dataValue == ConstNone)
                dataValue = ConstOne;
            
            _data = dataValue | GetFlags(_data);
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
        
        /// <summary>
        /// Возвращает маску битов, которые были включены в prev, но выключены в next.
        /// Это diff-маска, а не состояние выбора: она НЕ обязана подчиняться
        /// allowMultiple/allowEmpty prev — иначе легитимный "пустой" или
        /// многобитовый diff мог бы быть искажён валидацией состояния выбора.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BitMask64 GetDisableMask(BitMask64 prev, BitMask64 next)
        {
            var value = prev.Value & ~next.Value;
            var result = default(BitMask64);
            result.RawData = Combine(value, GetFlags(prev.RawData));
            return result;
        }
        /// <summary>
        /// Возвращает маску битов, которые были выключены в prev, но включены в next.
        /// См. примечание к GetDisableMask — результат намеренно строится в обход
        /// авто-коррекции конструктора, чтобы не терять и не подменять биты diff'а.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static BitMask64 GetEnableMask(BitMask64 prev, BitMask64 next)
        {
            var value = ~prev.Value & next.Value;
            var result = default(BitMask64);
            result.RawData = Combine(value, GetFlags(prev.RawData));
            return result;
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
        private static ulong FixValueForConstruct(ulong value, ulong flags)
        {
            value = GetValue(value);
            flags = GetFlags(flags);
            var allowEmpty = GetBit(flags, AllowEmptyIndex);
            var allowMultiple = GetBit(flags, AllowMultipleIndex);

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
        private static ulong FixValueForConstruct(ulong data)
        {
            var value = GetValue(data);
            var flags = GetFlags(data);
            var allowEmpty = GetBit(data, AllowEmptyIndex);
            var allowMultiple = GetBit(data, AllowMultipleIndex);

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

#if ENABLE_UNITY_COLLECTIONS_CHECKS
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private static void CheckIndex(int index)
        {
            if (index is < 0 or >= Length)
                throw new IndexOutOfRangeException($"Index {index} out of range [0, {Length - 1}]");
        }
#endif

        public Enumerator GetEnumerator() => new(this);
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        IEnumerator<bool> IEnumerable<bool>.GetEnumerator() => new Enumerator(this);

        public struct Enumerator : IEnumerator<bool>
        {
            private readonly BitMask64 _mask;
            private int _index;
            
            public Enumerator(BitMask64 mask)
            {
                _mask = mask;
                _index = -1;
            }

            public bool MoveNext()
            {
                _index++;
                return _index < Length;
            }
            public void Reset()
            {
                _index = -1;
            }
            public void Dispose()
            {
                Reset();
            }

            public bool Current => GetBit(_mask.RawData, _index);
            public int CurrentIndex => _index;
            object IEnumerator.Current => Current;
        }
    }
}