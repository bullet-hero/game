using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;
using UnityEngine.Assertions;

namespace BH.Shared.Collections
{
    [DebuggerDisplay("Offset = {Offset}, Length = {Length}, Capacity = {Capacity}")]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct SubList
    {
        public int Offset;
        public int Length;
        public int Capacity;

        public SubList(int offset, int length, int capacity)
        {
            Offset = offset;
            Length = length;
            Capacity = capacity;
        }

        public const int InvalidLength = -1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid() => Length > InvalidLength;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static bool IsValid(int length) => length > InvalidLength;
    }

    // Jagged list but for Jobs
    // [NativeContainer]
    // [NativeContainerSupportsMinMaxWriteRestriction]
    [DebuggerDisplay("ValidListsCount = {ValidListsCount}, TotalElements = {TotalElements}")]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public unsafe struct NativeFlattenedList<T> : IEnumerable<T>, IDisposable where T : unmanaged
    {
        #region Data

        [NativeDisableUnsafePtrRestriction] internal NativeList<T> Data;
        internal NativeList<SubList> SubLists;
        internal NativeReference<int> VersionRef;

        internal readonly int ElementCapacity;
        public int Version => VersionRef.Value;
        public int TotalElements { get; internal set; }

        public int ValidListsCount { get; internal set; }
        public int InvalidListsCount { get; internal set; }

        #endregion

        #region Fields

        public int DataCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.Length;
        }

        public int SubListsCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => SubLists.Length;
        }

        /// <summary> Defragmentation for lists (call Defragment at 30%+, ratio > 0.3f) </summary>
        public float DefragmentRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => SubListsCount == 0 ? 0f : InvalidListsCount / (float)SubListsCount;
        }

        /// <summary> Defragmentation for elements </summary>
        public float DefragmentElementsRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.Length == 0 ? 0f : TotalElements / (float)Data.Length;
        }

        #endregion

        #region Constructors / Dispose / Clear

        public NativeFlattenedList(AllocatorManager.AllocatorHandle allocator) : this(
            NativeCollectionsValues.DefaultListsCapacity,
            NativeCollectionsValues.DefaultElementCapacity, allocator)
        {
        }

        public NativeFlattenedList(int listsCapacity, AllocatorManager.AllocatorHandle allocator) : this(listsCapacity,
            NativeCollectionsValues.DefaultElementCapacity, allocator)
        {
        }

        public NativeFlattenedList(int listsCapacity, int elementCapacity, AllocatorManager.AllocatorHandle allocator)
        {
            ElementCapacity = elementCapacity;
            Data = new NativeList<T>(listsCapacity * elementCapacity, allocator);
            SubLists = new NativeList<SubList>(listsCapacity, allocator);
            VersionRef = new NativeReference<int>(0, allocator);

            TotalElements = 0;
            InvalidListsCount = 0;
            ValidListsCount = 0;
        }

        public void Dispose()
        {
            Data.Dispose();
            SubLists.Dispose();
            VersionRef.Dispose();
        }

        public void Clear()
        {
            VersionRef.Value++;
            Data.Clear();
            SubLists.Clear();

            TotalElements = 0;
            InvalidListsCount = 0;
            ValidListsCount = 0;
        }

        #endregion

        #region Readonly

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SubList GetSubList(int listIndex)
        {
            AssertListIndex(listIndex);
            return SubLists[listIndex];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetLength(int listIndex)
        {
            AssertListIndex(listIndex);
            return SubLists[listIndex].Length;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetCapacity(int listIndex)
        {
            AssertListIndex(listIndex);
            return SubLists[listIndex].Capacity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetOffset(int listIndex)
        {
            AssertListIndex(listIndex);
            return SubLists[listIndex].Offset;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T ElementAt(int directIndex)
        {
            AssertDirectIndex(directIndex);
            return ref Data.ElementAt(directIndex);
        }

        // The flat storage every sub-list is a window into, for callers that resolved an element's
        // direct index once (GetOffset + element index) and want to read/write it repeatedly without
        // paying the lookup again - the reason Version exists: a direct index stays correct only
        // until the next structural change, so cache Version alongside it and re-resolve when they
        // diverge. Jobs are the intended consumer; a plain NativeArray write needs no hashing and
        // parallelizes, while GetElement/SetElement do not.

        /// <summary> The flat backing storage. Indices into it are only valid while <see cref="Version"/> is unchanged. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeArray<T> AsDataArray()
        {
            AssertCreated();
            return Data.AsArray();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsListEmpty()
        {
            AssertCreated();
            return SubLists.Length == 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsElementEmpty(int listIndex)
        {
            AssertSubListValid(listIndex);
            return SubLists[listIndex].Length == 0;
        }

        #endregion

        #region SetImpl

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetSubListValue(int listIndex, int offset, int length, int capacity)
        {
            SubLists[listIndex] = new SubList(offset, length, capacity);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetLengthValue(int listIndex, int length)
        {
            var subList = SubLists[listIndex];
            subList.Length = length;
            SubLists[listIndex] = subList;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetCapacityValue(int listIndex, int capacity)
        {
            var subList = SubLists[listIndex];
            subList.Capacity = capacity;
            SubLists[listIndex] = subList;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetOffsetValue(int listIndex, int offset)
        {
            var subList = SubLists[listIndex];
            subList.Offset = offset;
            SubLists[listIndex] = subList;
        }

        #endregion

        #region Valid/Invalid

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValidVersion(int version) => Version == version;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid(int listIndex)
        {
            AssertListIndex(listIndex);
            return SubLists[listIndex].IsValid();
        }

        public void SetValid(int listIndex, bool value)
        {
            AssertListIndex(listIndex);

            var currentValid = SubLists[listIndex].IsValid();
            if (currentValid == value) return;

            if (value) SetValidInternal(listIndex);
            else SetInvalidInternal(listIndex);
        }

        public void SetValid(int listIndex)
        {
            AssertListIndex(listIndex);

            if (SubLists[listIndex].IsValid()) return;
            SetValidInternal(listIndex);
        }

        public void SetInvalid(int listIndex)
        {
            AssertListIndex(listIndex);

            if (!SubLists[listIndex].IsValid()) return;
            SetInvalidInternal(listIndex);
        }
        // Both bump the version: flipping a sub-list's validity is a structural change, so an
        // enumerator running over the list must fail fast rather than walk a slot that just died.
        // RemoveListAt already did this - killing a list through SetInvalid has to match it, since
        // that is now how NativeListedHashMap.Remove retires a key.

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetValidInternal(int listIndex)
        {
            VersionRef.Value++;
            SetLengthValue(listIndex, 0);
            InvalidListsCount--;
            ValidListsCount++;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetInvalidInternal(int listIndex)
        {
            VersionRef.Value++;
            var subList = SubLists[listIndex];
            TotalElements -= subList.Length;
            SetLengthValue(listIndex, SubList.InvalidLength);
            ValidListsCount--;
            InvalidListsCount++;
        }

        #endregion

        #region Indexers

        public T this[int listIndex, int elementIndex]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetElement(listIndex, elementIndex);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => SetElement(listIndex, elementIndex, value);
        }

        public NativeSlice<T> this[int listIndex]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetSlice(listIndex);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => SetRange(listIndex, value);
        }

        #endregion

        #region Single Elements

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasElements(int listIndex)
        {
            AssertListIndex(listIndex);
            return GetLength(listIndex) > 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetElement(int listIndex, int elementIndex)
        {
            AssertIndexes(listIndex, elementIndex);
            return Data[GetOffset(listIndex) + elementIndex];
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetElement(int listIndex, int elementIndex, out T value)
        {
            if (listIndex < 0 || listIndex >= SubListsCount)
            {
                value = default;
                return false;
            }

            var subList = SubLists[listIndex];
            if (!subList.IsValid() || elementIndex < 0 || elementIndex >= subList.Length)
            {
                value = default;
                return false;
            }

            value = Data[subList.Offset + elementIndex];
            return true;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetElement(int listIndex, int elementIndex, T value)
        {
            AssertIndexes(listIndex, elementIndex);
            Data[GetOffset(listIndex) + elementIndex] = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetElement(int directIndex, T value)
        {
            AssertDirectIndex(directIndex);
            Data[directIndex] = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetElement(int listIndex, int elementIndex, T value)
        {
            if (listIndex < 0 || listIndex >= SubListsCount)
                return false;

            var subList = SubLists[listIndex];
            if (!subList.IsValid() || elementIndex < 0 || elementIndex >= subList.Length)
                return false;

            Data[subList.Offset + elementIndex] = value;
            return true;
        }

        #endregion

        #region Readonly Slices

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeSlice<T> GetSlice(int listIndex)
        {
            AssertSubListValid(listIndex);

            var subList = SubLists[listIndex];
            return new NativeSlice<T>(Data.AsArray(), subList.Offset, subList.Length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetSlice(int listIndex, out NativeSlice<T> slice)
        {
            if (listIndex < 0 || listIndex >= SubListsCount)
            {
                slice = default;
                return false;
            }

            var subList = SubLists[listIndex];
            if (!SubList.IsValid(subList.Length))
            {
                slice = default;
                return false;
            }

            slice = new NativeSlice<T>(Data.AsArray(), subList.Offset, subList.Length);
            return true;
        }

        #endregion

        #region AddSubList

        public void AddSubList(NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            AddSubList(0, ElementCapacity, options);
        }

        public void AddSubList(int length, int capacity,
            NativeArrayOptions options = NativeArrayOptions.ClearMemory) // as last
        {
            VersionRef.Value++;

            var oldLength = DataCount;
            capacity = capacity >= 0 ? capacity : ElementCapacity;
            var list = new SubList(oldLength, length, capacity);
            SubLists.Add(list);

            Data.Resize(oldLength + capacity, options);
            if (options == NativeArrayOptions.UninitializedMemory && list.IsValid()) // anyway must clear valid elements
                UnsafeUtility.MemClear(Data.GetUnsafePtr() + list.Offset, list.Length * sizeof(T));

            if (SubList.IsValid(length))
            {
                TotalElements += length;
                ValidListsCount++;
            }
            else InvalidListsCount++;
        }

        public void AddSubList(ReadOnlySpan<T> span,
            NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            VersionRef.Value++;

            var oldLength = DataCount;
            var capacity = math.max(span.Length, ElementCapacity);
            var list = new SubList(oldLength, span.Length, capacity);
            SubLists.Add(list);

            Data.Resize(oldLength + capacity, options);

            for (var i = 0; i < span.Length; i++)
                Data[i + oldLength] = span[i];

            TotalElements += span.Length;
            ValidListsCount++;
        }

        public void AddSubList(IEnumerable<T> enumerable, int count,
            NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            VersionRef.Value++;

            var oldLength = DataCount;
            var capacity = math.max(count, ElementCapacity);
            var list = new SubList(oldLength, count, capacity);
            SubLists.Add(list);

            Data.Resize(oldLength + capacity, options);

            var counter = 0;
            using var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext() && counter < count)
            {
                Data[oldLength + counter] = enumerator.Current;
                counter++;
            }

            TotalElements += count;
            ValidListsCount++;
        }

        public void AddSubList(NativeSlice<T> slice,
            NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            VersionRef.Value++;

            var oldLength = DataCount;
            var capacity = math.max(slice.Length, ElementCapacity);
            var list = new SubList(oldLength, slice.Length, capacity);
            SubLists.Add(list);

            Data.Resize(oldLength + capacity, options);

            var dstPtr = Data.GetUnsafePtr() + oldLength;
            var srcPtr = slice.GetUnsafeReadOnlyPtr();
            UnsafeUtility.MemCpy(dstPtr, srcPtr, slice.Length * sizeof(T));

            TotalElements += slice.Length;
            ValidListsCount++;
        }

        #endregion

        #region Add

        public void Add(int listIndex, in T value)
        {
            AssertSubListValid(listIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            if (subList.Length < subList.Capacity)
            {
                Data[subList.Offset + subList.Length] = value;

                subList.Length++;
                TotalElements++;
                return;
            }

            var oldLength = subList.Length;
            AssertResize(subList.Length, 1);
            Resize(listIndex, subList.Length + 1);
            Data[subList.Offset + oldLength] = value;
        }

        public void AddReplicate(int listIndex, in T value, int count)
        {
            AssertListIndex(listIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            if (oldLength > subList.Capacity - count)
            {
                AssertResize(oldLength, count);
                Resize(listIndex, oldLength + count);
            }
            else
            {
                subList.Length += count;
                TotalElements += count;
            }

            fixed (void* ptr = &value)
            {
                var dst = Data.GetUnsafePtr() + subList.Offset + oldLength;
                UnsafeUtility.MemCpyReplicate(dst, ptr, UnsafeUtility.SizeOf<T>(), count);
            }
        }

        public void AddNoResize(int listIndex, in T value)
        {
            AssertListIndex(listIndex);
            ref var subList = ref SubLists.ElementAt(listIndex);
            AssertAddNoResize(subList.Length, subList.Capacity, 1);
            VersionRef.Value++;

            UnsafeUtility.WriteArrayElement(Data.GetUnsafePtr(), subList.Offset + subList.Length, value);

            subList.Length += 1;
            TotalElements += 1;
        }

        #endregion

        #region AddRange

        public void AddRange(int listIndex, ReadOnlySpan<T> span)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, span.Length);
            Resize(listIndex, oldLength + span.Length);

            var dataOffset = subList.Offset + oldLength;
            for (var i = 0; i < span.Length; i++)
                Data[dataOffset + i] = span[i];
        }

        public void AddRange(int listIndex, IEnumerable<T> enumerable, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, count);
            Resize(listIndex, oldLength + count);

            int counter = 0, dataOffset = subList.Offset + oldLength;
            using var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext()) // && counter < count)
            {
                Data[dataOffset + counter] = enumerator.Current;
                counter++;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void AddRange(int listIndex, NativeSlice<T> slice)
        {
            AddRange(listIndex, slice.GetUnsafePtr(), slice.Length);
        }

        public void AddRange(int listIndex, void* ptr, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, count);
            Resize(listIndex, oldLength + count);

            void* dst = Data.GetUnsafePtr() + subList.Offset + oldLength;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
        }

        #endregion

        #region AddRangeNoResize

        public void AddRangeNoResize(int listIndex, ReadOnlySpan<T> slice)
        {
            AssertListIndex(listIndex);
            ref var subList = ref SubLists.ElementAt(listIndex);
            AssertAddNoResize(subList.Length, subList.Capacity, slice.Length);
            VersionRef.Value++;

            for (var i = 0; i < slice.Length; i++)
                Data[subList.Offset + subList.Length + i] = slice[i];

            subList.Length += slice.Length;
            TotalElements += slice.Length;
        }

        public void AddRangeNoResize(int listIndex, NativeSlice<T> slice)
        {
            AddRangeNoResize(listIndex, slice.GetUnsafePtr(), slice.Length);
        }

        public void AddRangeNoResize(int listIndex, void* ptr, int count)
        {
            AssertListIndex(listIndex);
            ref var subList = ref SubLists.ElementAt(listIndex);
            AssertAddNoResize(subList.Length, subList.Capacity, count);
            VersionRef.Value++;

            void* dst = Data.GetUnsafePtr() + subList.Offset + subList.Length;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));

            subList.Length += count;
            TotalElements += count;
        }

        #endregion

        #region SetRange

        public void SetRange(int listIndex, ReadOnlySpan<T> span)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, span.Length);
            Resize(listIndex, oldLength + span.Length);

            var dataOffset = subList.Offset;
            for (var i = 0; i < span.Length; i++)
                Data[dataOffset + i] = span[i];
        }

        public void SetRange(int listIndex, int startElementIndex, ReadOnlySpan<T> span)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, startElementIndex + span.Length);
            Resize(listIndex, startElementIndex + oldLength + span.Length);

            var dataOffset = subList.Offset + startElementIndex;
            for (var i = 0; i < span.Length; i++)
                Data[dataOffset + i] = span[i];
        }

        public void SetRange(int listIndex, IEnumerable<T> enumerable, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, count);
            Resize(listIndex, oldLength + count);

            int counter = 0, dataOffset = subList.Offset;
            using var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext()) // && counter < count)
            {
                Data[dataOffset + counter] = enumerator.Current;
                counter++;
            }
        }

        public void SetRange(int listIndex, int startElementIndex, IEnumerable<T> enumerable, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, startElementIndex + count);
            Resize(listIndex, startElementIndex + oldLength + count);

            int counter = 0, dataOffset = subList.Offset + startElementIndex;
            using var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext()) // && counter < count)
            {
                Data[dataOffset + counter] = enumerator.Current;
                counter++;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetRange(int listIndex, NativeSlice<T> slice)
        {
            SetRange(listIndex, slice.GetUnsafePtr(), slice.Length);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetRange(int listIndex, int startElementIndex, NativeSlice<T> slice)
        {
            SetRange(listIndex, startElementIndex, slice.GetUnsafePtr(), slice.Length);
        }

        public void SetRange(int listIndex, void* ptr, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, count);
            Resize(listIndex, oldLength + count);

            void* dst = Data.GetUnsafePtr() + subList.Offset;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
        }

        public void SetRange(int listIndex, int startElementIndex, void* ptr, int count)
        {
            AssertListIndex(listIndex);

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            AssertResize(oldLength, startElementIndex + count);
            Resize(listIndex, startElementIndex + oldLength + count);

            void* dst = Data.GetUnsafePtr() + subList.Offset + startElementIndex;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
        }

        #endregion

        #region InsertRange

        public void InsertRange(int listIndex, int elementIndex, int count,
            NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            InsertRangeWithBeginEnd(listIndex, elementIndex, elementIndex + count, options);
        }

        public void InsertRangeWithBeginEnd(int listIndex, int begin, int end,
            NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            AssertListIndex(listIndex);
            AssertBeginEndNoLength(begin, end);
            VersionRef.Value++;

            var items = end - begin;
            if (items < 1) return;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - items)
            {
                AssertResize(oldLength, items);
                Resize(listIndex, oldLength + items);
            }
            else
            {
                subList.Length += items;
                TotalElements += items;
            }

            var itemsToCopy = oldLength - begin;
            if (itemsToCopy < 1) return;

            var dst = Data.GetUnsafePtr() + subList.Offset + subList.Length - 1;
            var src = dst - items;
            for (var i = 0; i < itemsToCopy; i++)
                *dst-- = *src--;

            if (options == NativeArrayOptions.ClearMemory)
                UnsafeUtility.MemClear(Data.GetUnsafePtr() + subList.Offset + begin, items * sizeof(T));
        }

        #endregion

        #region Resize/SetCapacity

        public void Resize(int listIndex, int length)
        {
            AssertListIndex(listIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);

            if (length > subList.Capacity)
                SetCapacity(listIndex, length);

            var oldLength = subList.Length;
            subList.Length = length;

            TotalElements += length - oldLength;
        }

        public void SetCapacity(int listIndex, int capacity)
        {
            AssertListIndex(listIndex);
            VersionRef.Value++;

            var newCapacity = math.max(capacity, CollectionHelper.CacheLineSize / sizeof(T));
            var ceilPow2 = math.ceilpow2((long)newCapacity);
            newCapacity = (int)math.min(NativeCollectionsValues.MaxCapacity, ceilPow2);

            var subList = SubLists[listIndex];
            Assert.IsTrue(newCapacity >= subList.Capacity, "SetCapacity currently supports only growth.");
            if (newCapacity == subList.Capacity) return;

            SetCapacityExact(listIndex, newCapacity);
        }

        private void SetCapacityExact(int listIndex, int newCapacity)
        {
            ref var subList = ref SubLists.ElementAt(listIndex);
            var allocatedSize = newCapacity - subList.Capacity;
            var newLength = Data.Length + allocatedSize;
            Data.Resize(newLength, NativeArrayOptions.UninitializedMemory);

            var dst = Data.GetUnsafePtr() + Data.Length - 1;
            var src = dst - allocatedSize;
            var size = Data.Length - (subList.Offset + newCapacity);
            for (var i = 0; i < size; i++)
                *dst-- = *src--;

            subList.Capacity = newCapacity;
            for (var i = listIndex + 1; i < SubListsCount; i++)
            {
                subList = ref SubLists.ElementAt(i);
                subList.Offset += allocatedSize; // shift to new allocated size
            }
        }

        #endregion

        #region RemoveList

        public void RemoveListLast()
        {
            AssertAnyLists();
            VersionRef.Value++;

            var subList = SubLists[^1];
            SubLists.Length--; // delete last
            Data.Length -= subList.Capacity;

            if (subList.IsValid())
            {
                TotalElements -= subList.Length;
                ValidListsCount--;
            }
            else
            {
                InvalidListsCount--;
            }
        }

        public void RemoveLast(int listIndex)
        {
            AssertSubListValid(listIndex);
            AssertHasElements(listIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            subList.Length--;

            TotalElements -= 1;
        }

        public void RemoveListAt(int listIndex)
        {
            AssertListIndex(listIndex);
            VersionRef.Value++;

            var subList = SubLists[listIndex];

            SubLists.RemoveAt(listIndex); // delete by index
            for (var i = listIndex; i < SubListsCount; i++)
            {
                ref var subListNext = ref SubLists.ElementAt(i);
                subListNext.Offset -= subList.Capacity;
            }

            Data.RemoveRange(subList.Offset, subList.Capacity);

            if (subList.IsValid())
            {
                TotalElements -= subList.Length;
                ValidListsCount--;
            }
            else
            {
                InvalidListsCount--;
            }
        }

        #endregion

        #region Remove

        public void RemoveAt(int listIndex, int elementIndex)
        {
            AssertIndexes(listIndex, elementIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var newLength = --subList.Length;

            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = dst + 1;

            for (var i = elementIndex; i < newLength; i++)
                *dst++ = *src++;

            TotalElements -= 1;
        }

        public void RemoveAtSwapBack(int listIndex, int elementIndex)
        {
            AssertIndexes(listIndex, elementIndex);
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var newLength = --subList.Length;

            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + newLength;

            var temp = *dst;
            *dst = *src;
            *src = temp;

            TotalElements -= 1;
        }

        #endregion

        #region RemoveRange

        public void RemoveRange(int listIndex, int elementIndex, int count)
        {
            AssertIndexes(listIndex, elementIndex);
            if (count <= 0) return;
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var copyFrom = math.min(elementIndex + count, subList.Length);

            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + copyFrom;
            var size = subList.Length - copyFrom;
            for (var i = 0; i < size; i++)
                *dst++ = *src++;

            var actualCount = math.min(count, subList.Length - elementIndex);
            subList.Length -= actualCount;
            TotalElements -= actualCount;
        }

        public void RemoveRangeSwapBack(int listIndex, int elementIndex, int count)
        {
            AssertIndexes(listIndex, elementIndex);
            if (count <= 0) return;
            VersionRef.Value++;

            ref var subList = ref SubLists.ElementAt(listIndex);
            var copyFrom = math.max(subList.Length - count, elementIndex + count);

            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + copyFrom;
            var size = subList.Length - copyFrom;
            for (var i = 0; i < size; i++)
                *dst++ = *src++;

            var actualCount = math.min(count, subList.Length - elementIndex);
            subList.Length -= actualCount;
            TotalElements -= actualCount;
        }

        #endregion

        // THE ONLY WAY MEMORY LEAVES THIS STRUCTURE SHORT OF Dispose. Defragment compacts what the
        // sub-lists occupy but never touches what the backing lists RESERVE, and NativeList keeps its
        // capacity when its Length falls - so a structure that once held a hundred thousand elements
        // goes on holding the allocation for them after every one has been removed. That is correct
        // while the structure is in use (it is what keeps a re-fill free) and wrong at a lifetime
        // boundary, which is the only place this is called from.
        //
        // `shrinkValidCapacities: true` is the point rather than a detail: without it every surviving
        // sub-list keeps the capacity it peaked at, and Data.Length - which is what TrimExcess trims
        // to - stays the sum of those peaks.

        /// <summary> Compacts, then hands back everything the backing lists reserved beyond what is
        /// actually held. Invalidates every live enumerator, exactly as <see cref="Defragment"/>
        /// does. </summary>
        // THE OTHER HALF OF TrimExcess, and the reason both exist: this structure grows by
        // doubling, so filling it from empty pays a reallocation and a copy per doubling. A caller
        // that knows what is coming - a level build, which counted it off the model - pays one.
        // Growth only: a reserve below what is already held is not a request to drop anything.

        /// <summary> Reserves room for <paramref name="subLists"/> sub-lists and
        /// <paramref name="elements"/> elements of flat storage, if that is more than is reserved
        /// now. </summary>
        public void EnsureCapacity(int subLists, int elements)
        {
            AssertCreated();

            if (subLists > SubLists.Capacity) SubLists.Capacity = subLists;
            if (elements > Data.Capacity) Data.Capacity = elements;
        }

        public void TrimExcess()
        {
            Defragment(shrinkValidCapacities: true);

            Data.TrimExcess();
            SubLists.TrimExcess();
        }

        public void Defragment(bool shrinkValidCapacities = false)
        {
            var writeListIndex = 0;
            var dataWriteOffset = 0;

            for (var readListIndex = 0; readListIndex < SubListsCount; readListIndex++)
            {
                var subList = SubLists[readListIndex];
                if (!subList.IsValid()) continue;

                var newCapacity = shrinkValidCapacities ? subList.Length : subList.Capacity;

                // Move data in-place
                if (dataWriteOffset != subList.Offset)
                {
                    var elementSize = UnsafeUtility.SizeOf<T>();
                    var srcPtr = (byte*)Data.GetUnsafePtr() + subList.Offset * elementSize;
                    var dstPtr = (byte*)Data.GetUnsafePtr() + dataWriteOffset * elementSize;
                    var bytesToCopy = subList.Length * elementSize;

                    UnsafeUtility.MemMove(dstPtr, srcPtr, bytesToCopy);
                }

                SubLists[writeListIndex] = new SubList(dataWriteOffset, subList.Length, newCapacity);

                dataWriteOffset += newCapacity;
                writeListIndex++;
            }

            SubLists.Length = writeListIndex;
            Data.Length = dataWriteOffset;
            InvalidListsCount = 0;
        }

        #region Enumerator

        public Enumerator GetEnumerator() => new(this);

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        IEnumerator<T> IEnumerable<T>.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<T>
        {
            private NativeFlattenedList<T> _list;
            private int _currentSubList;
            private int _currentElement;
            private int _savedVersion;

            public Enumerator(NativeFlattenedList<T> list)
            {
                _list = list;
                _currentSubList = 0;
                _currentElement = -1;
                _savedVersion = list.Version;
            }

            public bool MoveNext()
            {
                if (!_list.IsValidVersion(_savedVersion))
                    throw new InvalidOperationException("Collection was modified");

                if (_currentSubList < _list.SubListsCount)
                {
                    _currentElement++;
                    if (_currentElement >= _list.GetLength(_currentSubList)) // if index is out of list bounds
                    {
                        // go to next array
                        _currentSubList++;
                        _currentElement = 0;
                    }
                }

                while (_currentSubList < _list.SubListsCount)
                {
                    if (_list.HasElements(_currentSubList)) // must point to any element
                        return true; // -1 - invalid, 0 - no elements

                    // otherwise go to next list
                    _currentSubList++;
                }

                return false;
            }

            public void Reset()
            {
                _currentSubList = 0;
                _currentElement = -1;
                _savedVersion = _list.Version;
            }

            object IEnumerator.Current => Current;
            public T Current => _list.GetElement(_currentSubList, _currentElement);

            public void Dispose()
            {
            }
        }

        #endregion

        #region Asserts

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertCreated()
        {
            if (!SubLists.IsCreated)
                throw new InvalidOperationException("This list is already disposed");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertListIndex(int listIndex)
        {
            if (listIndex < 0 || listIndex >= SubListsCount)
                throw new IndexOutOfRangeException($"ListIndex {listIndex} is out of range [0, {SubListsCount})");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertDirectIndex(int directIndex)
        {
            if (directIndex < 0 || directIndex >= DataCount)
                throw new IndexOutOfRangeException($"DirectIndex {directIndex} is out of range [0, {DataCount})");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertIndexes(int listIndex, int elementIndex)
        {
            AssertListIndex(listIndex);
            AssertSubListValid(listIndex);

            var length = SubLists[listIndex].Length;
            if (elementIndex < 0 || elementIndex >= length)
                throw new IndexOutOfRangeException($"ElementIndex {elementIndex} is out of range [0, {length})");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertAnyLists()
        {
            if (SubListsCount <= 0)
                throw new InvalidOperationException("Doesn't have any lists");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertSubListValid(int listIndex)
        {
            AssertListIndex(listIndex);

            if (!SubList.IsValid(SubLists[listIndex].Length))
                throw new ArgumentOutOfRangeException($"SubList at index {listIndex} is invalid (in free list)");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertResize(int currentLength, int numElements)
        {
            var newLength = (long)currentLength + numElements;

            if (newLength > NativeCollectionsValues.MaxCapacity)
                throw new IndexOutOfRangeException($"Capacity is insufficient, and resize would fail (Capacity " +
                                                   $"{NativeCollectionsValues.MaxCapacity}, Length {currentLength}), requested length {newLength}!");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertAddNoResize(int length, int capacity, int toAdd)
        {
            if (length + toAdd > capacity)
                throw new ArgumentOutOfRangeException($"AddNoResize assumes that list capacity is sufficient" +
                                                      $"(Capacity {capacity}, Length {length}), requested length {length + toAdd}!");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertBeginEndNoLength(int begin, int end)
        {
            if (begin > end)
                throw new ArgumentException($"Value for begin {begin} index must less or equal to end {end}.");
            if (begin < 0)
                throw new ArgumentOutOfRangeException($"Value for begin {begin} must be positive.");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertHasElements(int listIndex)
        {
            if (SubLists[listIndex].Length <= 0)
                throw new InvalidOperationException(
                    $"Cannot RemoveLast: sublist at index {listIndex} is empty.");
        }

        #endregion
    }
}