using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Mathematics;

namespace BH.Shared.Collections
{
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
    public unsafe struct NativeFlattenedList<T> : IEnumerable<T>, IDisposable where T : unmanaged
    {
        [NativeDisableUnsafePtrRestriction]
        internal NativeList<T> Data;
        internal NativeList<SubList> SubLists;
        
        internal readonly int ElementCapacity;
        public int Version { get; internal set; }
        public int TotalElements { get; internal set; }

        public int ValidListsCount { get; internal set; }
        public int InvalidListsCount { get; internal set; }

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
        
        public NativeFlattenedList(Allocator allocator) : this(NativeCollectionsValues.DefaultListsCapacity, 
            NativeCollectionsValues.DefaultElementCapacity, allocator) { }
        public NativeFlattenedList(int listsCapacity, Allocator allocator) : this(listsCapacity, 
            NativeCollectionsValues.DefaultElementCapacity, allocator) { }

        public NativeFlattenedList(int listsCapacity, int elementCapacity, Allocator allocator)
        {
            ElementCapacity = elementCapacity;
            Data = new NativeList<T>(listsCapacity * elementCapacity, allocator);
            SubLists = new NativeList<SubList>(listsCapacity, allocator);
            
            Version = 0;
            TotalElements = 0;
            InvalidListsCount = 0;
            ValidListsCount = 0;
        }
        public void Dispose()
        {
            Data.Dispose();
            SubLists.Dispose();
        }
        public void Clear()
        {
            Version++;
            Data.Clear();
            SubLists.Clear();
            
            TotalElements = 0;
            InvalidListsCount = 0;
            ValidListsCount = 0;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public SubList GetSubList(int index)
        {
            AssertIndex(index);
            return SubLists[index];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetLength(int index)
        {
            AssertIndex(index);
            return SubLists[index].Length;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetCapacity(int index)
        {
            AssertIndex(index);
            return SubLists[index].Capacity;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetOffset(int index)
        {
            AssertIndex(index);
            return SubLists[index].Offset;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ref T ElementAt(int directIndex)
        {
            AssertDirectIndex(directIndex);
            return ref Data.ElementAt(directIndex);
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsListEmpty()
        {
            AssertCreated();
            return SubLists.Length == 0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsElementEmpty(int index)
        {
            AssertSubListValid(index);
            return SubLists[index].Length == 0;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetSubListValue(int index, int offset, int length, int capacity)
        {
            SubLists[index] = new SubList(offset, length, capacity);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetLengthValue(int index, int length)
        {
            var subList = SubLists[index];
            subList.Length = length;
            SubLists[index] = subList;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetCapacityValue(int index, int capacity)
        {
            var subList = SubLists[index];
            subList.Capacity = capacity;
            SubLists[index] = subList;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetOffsetValue(int index, int offset)
        {
            var subList = SubLists[index];
            subList.Offset = offset;
            SubLists[index] = subList;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValidVersion(int version) => Version == version;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool IsValid(int index)
        {
            AssertIndex(index);
            return SubLists[index].IsValid();
        }
        public void SetValid(int index, bool value)
        {
            AssertIndex(index);

            var currentValid = SubLists[index].IsValid();
            if (currentValid == value) return;

            if (value) SetValidInternal(index);
            else SetInvalidInternal(index);
        }
        public void SetValid(int index)
        {
            AssertIndex(index);
            
            if (SubLists[index].IsValid()) return;
            SetValidInternal(index);
        }
        public void SetInvalid(int index)
        {
            AssertIndex(index);
            
            if (!SubLists[index].IsValid()) return;
            SetInvalidInternal(index);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetValidInternal(int index)
        {
            SetLengthValue(index, 0);
            InvalidListsCount--;
            ValidListsCount++;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void SetInvalidInternal(int index)
        {
            SetLengthValue(index, SubList.InvalidLength);
            ValidListsCount--;
            InvalidListsCount++;
        }
        
        public T this[int index, int elementIndex]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetElement(index, elementIndex);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => SetElement(index, elementIndex, value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool HasElements(int index)
        {
            AssertIndex(index);
            return GetLength(index) > 0;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T GetElement(int index, int elementIndex)
        {
            AssertIndexes(index, elementIndex);
            return Data[GetOffset(index) + elementIndex];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetElement(int index, int elementIndex, out T value)
        {
            if (index < 0 || index >= SubListsCount)
            {
                value = default;
                return false;
            }
            
            var subList = SubLists[index];
            if (!subList.IsValid() || elementIndex < 0 || elementIndex >= subList.Length)
            {
                value = default;
                return false;
            }

            value = Data[subList.Offset + elementIndex];
            return true;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetElement(int index, int elementIndex, T value)
        {
            AssertIndexes(index, elementIndex);
            Data[GetOffset(index) + elementIndex] = value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TrySetElement(int index, int elementIndex, T value)
        {
            if (index < 0 || index >= SubListsCount)
                return false;
            
            var subList = SubLists[index];
            if (!subList.IsValid() || elementIndex < 0 || elementIndex >= subList.Length)
                return false;

            Data[subList.Offset + elementIndex] = value;
            return true;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeSlice<T> GetSlice(int index)
        {
            AssertSubListValid(index);
            
            var subList = SubLists[index];
            return new NativeSlice<T>(Data.AsArray(), subList.Offset, subList.Length);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool TryGetSlice(int index, out NativeSlice<T> slice)
        {
            if (index < 0 || index >= SubListsCount)
            {
                slice = default;
                return false;
            }
            
            var subList = SubLists[index];
            if (!SubList.IsValid(subList.Length))
            {
                slice = default;
                return false;
            }
            
            slice = new NativeSlice<T>(Data.AsArray(), subList.Offset, subList.Length);
            return true;
        }

        public void AddSubList(NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            AddSubList(0, ElementCapacity, options);
        }
        public void AddSubList(int length, int capacity, NativeArrayOptions options = NativeArrayOptions.ClearMemory) // as last
        {
            Version++;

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
        public void AddSubList(ReadOnlySpan<T> span, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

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
        public void AddSubList(IEnumerable<T> enumerable, int count, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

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
        public void AddSubList(NativeSlice<T> slice, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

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

        public void Add(int index, in T value)
        {
            AssertSubListValid(index);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            if (subList.Length < subList.Capacity)
            {
                Data[subList.Offset + subList.Length] = value;
                
                subList.Length++;
                TotalElements++;
                return;
            }

            var oldLength = subList.Length;
            AssertResize(subList.Length, 1);
            Resize(index, subList.Length + 1);
            Data[subList.Offset + oldLength] = value;
        }
        
        public void AddReplicate(int index, in T value, int count)
        {
            AssertIndex(index);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;
            
            if (oldLength > subList.Capacity - count)
            {
                AssertResize(oldLength, count);
                Resize(index, oldLength + count);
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
        
        public void AddNoResize(int index, in T value)
        {
            AssertIndex(index);
            ref var subList = ref SubLists.ElementAt(index);
            AssertAddNoResize(subList.Length, subList.Capacity, 1);
            Version++;
            
            UnsafeUtility.WriteArrayElement(Data.GetUnsafePtr(), subList.Length, value);
            
            subList.Length += 1;
            TotalElements += 1;
        }
        
        public void AddRange(int index, ReadOnlySpan<T> span)
        {
            AssertIndex(index);
            
            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - span.Length)
            {
                AssertResize(oldLength, span.Length);
                Resize(index, oldLength + span.Length);
            }
            else
            {
                subList.Length += span.Length;
                TotalElements += span.Length;
            }

            for (var i = 0; i < span.Length; i++)
                Data[subList.Offset + oldLength + i] = span[i];
        }
        public void AddRange(int index, IEnumerable<T> enumerable, int count)
        {
            AssertIndex(index);
            
            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - count)
            {
                AssertResize(oldLength, count);
                Resize(index, oldLength + count);
            }
            else
            {
                subList.Length += count;
                TotalElements += count;
            }

            var counter = 0;
            using var enumerator = enumerable.GetEnumerator();
            while (enumerator.MoveNext() && counter < count)
            {
                Data[subList.Offset + oldLength + counter] = enumerator.Current;
                counter++;
            }
        }
        public void AddRange(int index, NativeSlice<T> slice)
        {
            AddRange(index, slice.GetUnsafePtr(), slice.Length);
        }
        public void AddRange(int index, void* ptr, int count)
        {
            AssertIndex(index);
            
            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - count)
            {
                AssertResize(oldLength, count);
                Resize(index, oldLength + count);
            }
            else
            {
                subList.Length += count;
                TotalElements += count;
            }

            void* dst = Data.GetUnsafePtr() + subList.Offset + oldLength;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
        }
        
        public void AddRangeNoResize(int index, ReadOnlySpan<T> slice)
        {
            AssertIndex(index);
            ref var subList = ref SubLists.ElementAt(index);
            AssertAddNoResize(subList.Length, subList.Capacity, slice.Length);
            Version++;
            
            for (var i = 0; i < slice.Length; i++)
                Data[subList.Offset + subList.Length + i] = slice[i];
            
            subList.Length += slice.Length;
            
            TotalElements += slice.Length;
        }
        public void AddRangeNoResize(int index, NativeSlice<T> slice)
        {
            AddRangeNoResize(index, slice.GetUnsafePtr(), slice.Length);
        }
        public void AddRangeNoResize(int index, void* ptr, int count)
        {
            AssertIndex(index);
            ref var subList = ref SubLists.ElementAt(index);
            AssertAddNoResize(subList.Length, subList.Capacity, count);
            Version++;
            
            void* dst = Data.GetUnsafePtr() + subList.Offset + subList.Length;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
            
            subList.Length += count;
            
            TotalElements += count;
        }
        
        public void InsertRange(int index, int elementIndex, int count, 
            NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            InsertRangeWithBeginEnd(index, elementIndex, elementIndex + count, options);
        }

        public void InsertRangeWithBeginEnd(int index, int begin, int end, 
            NativeArrayOptions options = NativeArrayOptions.ClearMemory)
        {
            AssertIndex(index);
            AssertBeginEndNoLength(begin, end);
            Version++;
            
            var items = end - begin;
            if (items < 1) return;

            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - items)
            {
                AssertResize(oldLength, items);
                Resize(index, oldLength + items);
            }
            else
            {
                subList.Length += items;
                TotalElements += items;
            }

            var itemsToCopy = subList.Length - begin;
            if (itemsToCopy < 1) return;

            var dst = Data.GetUnsafePtr() + subList.Offset + subList.Length;
            var src = dst - items;
            for (var i = 0; i < itemsToCopy; i++)
                *dst-- = *src--;

            if (options == NativeArrayOptions.ClearMemory)
                UnsafeUtility.MemClear(Data.GetUnsafePtr() + subList.Offset + begin, items * sizeof(T));
        }

        public void Resize(int index, int length)
        {
            AssertIndex(index);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);

            if (length > subList.Capacity)
                SetCapacity(index, length);

            var oldLength = subList.Length;
            subList.Length = length;
            
            TotalElements += length - oldLength;
        }

        public void SetCapacity(int index, int capacity)
        {
            AssertIndex(index);
            Version++;
            
            var newCapacity = math.max(capacity, CollectionHelper.CacheLineSize / sizeof(T));
            var ceilPow2 = math.ceilpow2((long)newCapacity);
            newCapacity = (int)math.min(NativeCollectionsValues.MaxCapacity, ceilPow2);

            var subList = SubLists[index];
            if (newCapacity == subList.Capacity) return;

            ResizeExact(index, newCapacity);
        }

        private void ResizeExact(int index, int newCapacity)
        {
            ref var subList = ref SubLists.ElementAt(index);
            var allocatedSize = newCapacity - subList.Capacity;
            var newLength = Data.Length + allocatedSize;
            Data.Resize(newLength, NativeArrayOptions.UninitializedMemory);
            
            var dst = Data.GetUnsafePtr() + Data.Length - 1;
            var src = dst - allocatedSize;
            var size = Data.Length - (subList.Offset + newCapacity);
            for (var i = 0; i < size; i++)
                *dst-- = *src--;
            
            subList.Capacity = newCapacity;
            for (var i = index + 1; i < SubListsCount; i++)
            {
                subList = ref SubLists.ElementAt(i);
                subList.Offset += allocatedSize; // shift to new allocated size
            }
        }
        
        public void RemoveListLast()
        {
            AssertAnyLists();
            Version++;

            var subList = SubLists[^1];
            SubLists.Length--; // delete last
            Data.Length -= subList.Capacity;
            
            TotalElements -= subList.Length;
            if (subList.IsValid())
                ValidListsCount--; else InvalidListsCount--;
        }
        public void RemoveLast(int index)
        {
            AssertSubListValid(index);
            Version++;

            ref var subList = ref SubLists.ElementAt(index);
            subList.Length--;
            
            TotalElements -= 1;
        }
        
        public void RemoveListAt(int index)
        {
            AssertIndex(index);
            Version++;

            var subList = SubLists[index];
            
            SubLists.RemoveAt(index); // delete by index
            for (var i = index; i < SubListsCount; i++)
            {
                ref var subListNext = ref SubLists.ElementAt(i);
                subListNext.Offset -= subList.Capacity;
            }
            
            Data.RemoveRange(subList.Offset, subList.Capacity);
            
            TotalElements -= subList.Length;
            if (subList.IsValid())
                ValidListsCount--; else InvalidListsCount--;
        }
        public void RemoveAt(int index, int elementIndex)
        {
            AssertIndexes(index, elementIndex);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            var newLength = --subList.Length;
            
            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = dst + 1;

            for (var i = elementIndex; i < newLength; i++)
                *dst++ = *src++;
            
            TotalElements -= 1;
        }
        
        public void RemoveAtSwapBack(int index, int elementIndex)
        {
            AssertIndexes(index, elementIndex);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            var newLength = --subList.Length;
            
            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + newLength;

            var temp = *dst;
            *dst = *src;
            *src = temp;
            
            TotalElements -= 1;
        }
        
        public void RemoveRange(int index, int elementIndex, int count)
        {
            AssertIndexes(index, elementIndex);
            if (count <= 0) return;
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            var copyFrom = math.min(elementIndex + count, subList.Length);
            
            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + copyFrom;
            var size = subList.Length - copyFrom;
            for (var i = 0; i < size; i++)
                *dst++ = *src++;
            
            subList.Length -= count;
            TotalElements -= count;
        }
        
        public void RemoveRangeSwapBack(int index, int elementIndex, int count)
        {
            AssertIndexes(index, elementIndex);
            if (count <= 0) return;
            Version++;

            ref var subList = ref SubLists.ElementAt(index);
            var copyFrom = math.max(subList.Length - count, elementIndex + count);
            
            var dst = Data.GetUnsafePtr() + subList.Offset + elementIndex;
            var src = Data.GetUnsafePtr() + subList.Offset + copyFrom;
            var size = subList.Length - copyFrom;
            for (var i = 0; i < size; i++)
                *dst++ = *src++;
            
            subList.Length -= count;
            TotalElements -= count;
        }
        
        public void Defragment(bool shrinkValidCapacities = false)
        {
            var writeIndex = 0;
            var dataWriteOffset = 0;
    
            for (var readIndex = 0; readIndex < SubListsCount; readIndex++)
            {
                var subList = SubLists[readIndex];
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
                
                SubLists[writeIndex] = new SubList(dataWriteOffset, subList.Length, newCapacity);
                
                dataWriteOffset += newCapacity;
                writeIndex++;
            }
    
            SubLists.Length = writeIndex;
            Data.Length = dataWriteOffset;
            InvalidListsCount = 0;
        }
        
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
                
                _currentElement++;

                if (_currentElement >= _list.GetLength(_currentSubList)) // if index is out of list bounds
                {
                    // go to next array
                    _currentSubList++;
                    _currentElement = 0;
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

            public void Dispose() { }
        }
        
        // Assert
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertCreated()
        {
            if (!SubLists.IsCreated)
                throw new InvalidOperationException("This list is already disposed");
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertIndex(int index)
        {
            if (index < 0 || index >= SubListsCount)
                throw new IndexOutOfRangeException($"Index {index} is out of range [0, {SubListsCount})");
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertDirectIndex(int directIndex)
        {
            if (directIndex < 0 || directIndex >= DataCount)
                throw new IndexOutOfRangeException($"DirectIndex {directIndex} is out of range [0, {DataCount})");
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertIndexes(int index, int elementIndex)
        {
            AssertIndex(index);
            AssertSubListValid(index);
            
            var length = SubLists[index].Length;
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
        private void AssertSubListValid(int index)
        {
            AssertIndex(index);

            if (!SubList.IsValid(SubLists[index].Length))
                throw new ArgumentOutOfRangeException($"SubList at index {index} is invalid (in free list)");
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
    }
}