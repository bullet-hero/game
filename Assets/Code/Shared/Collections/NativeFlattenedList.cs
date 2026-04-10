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
    [NativeContainer]
    [NativeContainerSupportsMinMaxWriteRestriction]
    [DebuggerDisplay("ValidListsCount = {ValidListsCount}, TotalElements = {TotalElements}")]
    public unsafe struct NativeFlattenedList<T> : IEnumerable<T>, IDisposable where T : unmanaged
    {
        [NativeDisableUnsafePtrRestriction]
        internal NativeList<T> Data;
        internal NativeList<SubList> SubLists;
        
        internal readonly int ElementCapacity;
        public int Version { get; private set; }
        public int TotalElements { get; private set; }

        public int ValidListsCount { get; private set; }
        public int InvalidListsCount { get; private set; }

        public int ElementsCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.Length;
        }
        public int ListsCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => SubLists.Length;
        }

        /// <summary> Defragmentation for lists (call Defragment at 30%+, ratio > 0.3f) </summary>
        public float DefragmentRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => ListsCount == 0 ? 0f : InvalidListsCount / (float)ListsCount;
        }
        
        /// <summary> Defragmentation for elements </summary>
        public float DefragmentElementsRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.Length == 0 ? 0f : TotalElements / (float)Data.Length;
        }
        
        public NativeFlattenedList(Allocator allocator) : this(4, 4, allocator) { }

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
        public ref T ElementAt(int index)
        {
            AssertIndex(index);
            return ref Data.ElementAt(index);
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
            AssertIndex(index);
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
        public void SetElement(int index, int elementIndex, T value)
        {
            AssertIndexes(index, elementIndex);
            Data[GetOffset(index) + elementIndex] = value;
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeSlice<T> GetSlice(int index)
        {
            AssertIndex(index);
            AssertSubListValid(index);
            
            var subList = SubLists[index];
            return new NativeSlice<T>(Data.AsArray(), subList.Offset, subList.Length);
        }
        
        public void AddList(int length, int capacity, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

            var oldLength = ElementsCount;
            capacity = math.max(capacity, ElementCapacity);
            var list = new SubList(oldLength, length, capacity);
            SubLists.Add(list);
            
            Data.Resize(oldLength + capacity, options);

            if (SubList.IsValid(length))
            {
                TotalElements += length;
                ValidListsCount++;
            }
            else InvalidListsCount++;
        }
        public void AddList(ReadOnlySpan<T> collection, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

            var oldLength = ElementsCount;
            var capacity = math.max(collection.Length, ElementCapacity);
            var list = new SubList(oldLength, collection.Length, capacity);
            SubLists.Add(list);
            
            Data.Resize(oldLength + capacity, options);
            for (var i = 0; i < capacity; i++)
                Data[i + oldLength] = collection[i];

            TotalElements += collection.Length;
            ValidListsCount++;
        }
        public void AddList(NativeSlice<T> slice, NativeArrayOptions options = NativeArrayOptions.UninitializedMemory) // as last
        {
            Version++;

            var oldLength = ElementsCount;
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
            AssertIndex(index);
            Version++;
            
            ref var subList = ref SubLists.ElementAt(index);
            if (subList.Length < subList.Capacity)
            {
                Data[subList.Length] = value;
                
                subList.Length++;
                TotalElements++;
                return;
            }

            AssertResize(subList.Length, 1);
            Resize(index, subList.Length + 1);
            Data[subList.Length] = value;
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
        
        public void AddRange(int index, ReadOnlySpan<T> slice)
        {
            AssertIndex(index);
            
            ref var subList = ref SubLists.ElementAt(index);
            var oldLength = subList.Length;

            if (subList.Length > subList.Capacity - slice.Length)
            {
                AssertResize(oldLength, slice.Length);
                Resize(index, oldLength + slice.Length);
            }
            else
            {
                subList.Length += slice.Length;
                TotalElements += slice.Length;
            }

            for (var i = 0; i < slice.Length; i++)
                Data[subList.Offset + oldLength + i] = slice[i];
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
            AssertAddNoResize(subList.Length, subList.Capacity, 1);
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
            AssertAddNoResize(subList.Length, subList.Capacity, 1);
            Version++;
            
            void* dst = Data.GetUnsafePtr() + subList.Offset + subList.Length;
            UnsafeUtility.MemCpy(dst, ptr, count * sizeof(T));
            
            subList.Length += count;
            
            TotalElements += count;
        }
        
        // TODO as Data.InsertRange
        // TODO as Data.InsertRangeWithBeginEnd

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
            
            var sizeOf = sizeof(T);
            var newCapacity = math.max(capacity, CollectionHelper.CacheLineSize / sizeOf);
            var ceilPow2 = math.ceilpow2((long)newCapacity);
            newCapacity = (int)math.min(UnsafeList<T>.MaxCapacity, ceilPow2);

            var subList = SubLists[index];
            if (newCapacity == subList.Capacity) return;

            ResizeExact(index, newCapacity);
        }

        private void ResizeExact(int index, int newCapacity)
        {
            var subList = SubLists[index];
            var allocatedSize = newCapacity - subList.Capacity;
            var newLength = Data.Length + allocatedSize;
            Data.Resize(newLength, NativeArrayOptions.UninitializedMemory);
            
            var dst = Data.GetUnsafePtr() + Data.Length - 1;
            var src = dst - allocatedSize;
            var size = Data.Length - (subList.Offset + newCapacity);
            for (var i = 0; i < size; i++)
                *dst-- = *src--;
            
            subList.Capacity = newCapacity;
            SubLists[index] = subList;
            for (var i = index + 1; i < ListsCount; i++)
            {
                subList = SubLists[i];
                subList.Offset += allocatedSize; // shift to new allocated size
                SubLists[index] = subList;
            }
        }
        
        public void RemoveListLast()
        {
            AssertAnyLists();
            Version++;

            var subList = SubLists[^1];
            SubLists.Length--;
            Data.Length -= subList.Capacity;
            
            TotalElements -= subList.Length;
            if (subList.IsValid())
                ValidListsCount--; else InvalidListsCount--;
        }
        public void RemoveLast(int elementIndex)
        {
            var index = SubLists.Length - 1;
            AssertIndexes(index, elementIndex);
            Version++;

            ref var subList = ref SubLists.ElementAt(index);
            SubLists.Length--;
            
            TotalElements -= 1;
        }
        
        public void RemoveListAt(int index)
        {
            AssertIndex(index);
            Version++;
            
            var subList = SubLists[index];
            SubLists.RemoveAt(index);
            
            var dst = Data.GetUnsafePtr() + subList.Offset;
            var src = dst + subList.Capacity;

            for (var i = 0; i < subList.Capacity; i++)
                *dst++ = *src++;
            Data.Length -= subList.Capacity;
            
            TotalElements -= subList.Capacity;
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

                if (_currentElement >= _list.GetLength(_currentElement)) // if index is out of list bounds
                {
                    // go to next array
                    _currentSubList++;
                    _currentElement = 0;
                }
                
                while (_currentSubList < _list.ListsCount)
                {
                    if (_list.HasElements(_currentSubList)) // must point to any element
                        return true; // -1 - invalid, 0 - no elements
                    
                    // otherwise go to next list
                    _currentSubList++;
                    _currentElement = 0;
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
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssertCreated()
        {
            Debug.Assert(SubLists.IsCreated, "This list is already disposed");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssertIndex(int index)
        {
            Debug.Assert(index >= 0 && index < SubLists.Length, 
                $"Index {index} is out of range [0, {SubLists.Length})");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssertIndexes(int index, int elementIndex)
        {
            AssertIndex(index);
            AssertSubListValid(index);
            
            var length = SubLists[index].Length;
            Debug.Assert(elementIndex >= 0 && elementIndex < length, 
                $"ElementIndex {elementIndex} is out of range [0, {length})");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssertAnyLists()
        {
            Debug.Assert(ListsCount > 0, "Doesn't have any lists");
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        private void AssertSubListValid(int index)
        {
            AssertIndex(index);
            
            Debug.Assert(SubList.IsValid(SubLists[index].Length), 
                $"SubList at index {index} is invalid (in free list)");
        }
        private void AssertResize(int currentLength, int numElements)
        {
            var newLength = (long)currentLength + numElements;

            Debug.Assert(newLength <= UnsafeList<T>.MaxCapacity, 
                $"Capacity is insufficient, and resize would fail (Capacity {UnsafeList<T>.MaxCapacity}, " +
                $"Length {currentLength}), requested length {newLength}!");
        }
        private void AssertAddNoResize(int length, int capacity, int toAdd)
        {
            Debug.Assert(length + toAdd < capacity, 
                $"AddNoResize assumes that list capacity is sufficient" +
                $"(Capacity {capacity}, Length {length}), requested length {length + toAdd}!");
        }
    }
}