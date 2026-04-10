using System;
using System.Diagnostics;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace BH.Shared.Collections
{
    // Jagged list but for Jobs
    [NativeContainer]
    [NativeContainerSupportsMinMaxWriteRestriction]
    [DebuggerDisplay("SubArrays = {SubArrayCount}, TotalElements = {TotalElements}")]
    public struct NativeFlatList2<T> : IDisposable where T : unmanaged, IComparable<T>
    {
        [NativeDisableUnsafePtrRestriction]
        private NativeList<T> _data;
        private NativeList<int> _offsets;
        private NativeList<int> _lengths;
        
        private NativeList<int> _freeSlots;
        private NativeList<int> _freeSlotLengths;
        
        private readonly Allocator _allocator;
        private int _version;
        private int _totalElements;
        
        public int SubArrayCount => _offsets.Length - _freeSlots.Length;
        public int TotalElements => _totalElements;
        
        /// <summary> Call Defragment at 30%+ (ratio > 0.3f) </summary>
        public float DefragmentRatio => SubArrayCount / (float)SubArrayCount;

        public float GetAverageSubArrayLength() => SubArrayCount > 0 ? (float)_totalElements / SubArrayCount : 0;

        public NativeFlatList2(Allocator allocator) : this(16, 4, allocator) { }
        public NativeFlatList2(int initialCapacity, Allocator allocator) : this(initialCapacity, 4, allocator) { }

        public NativeFlatList2(int initialCapacity, int initialSubArrayCapacity, Allocator allocator)
        {
            _data = new NativeList<T>(initialCapacity, allocator);
            _offsets = new NativeList<int>(initialSubArrayCapacity, allocator);
            _lengths = new NativeList<int>(initialSubArrayCapacity, allocator);
            _freeSlots = new NativeList<int>(initialSubArrayCapacity, allocator);
            _freeSlotLengths = new NativeList<int>(initialSubArrayCapacity, allocator);
            
            _allocator = allocator;
            _version = 0;
            _totalElements = 0;
        }
        public void Dispose()
        {
            _data.Dispose();
            _offsets.Dispose();
            _lengths.Dispose();
            
            _freeSlots.Dispose();
            _freeSlotLengths.Dispose();
        }
        
        public int AddSubArray(ReadOnlySpan<T> collection)
        {
            CheckInitialized();
            _version++;
            
            var count = collection.Length;
            if (count == 0) return -1;
            
            int subArrayIndex, offset;
            
            // Try free use slots
            if (_freeSlots.Length > 0)
            {
                subArrayIndex = _freeSlots[^1];
                offset = _offsets[subArrayIndex];
                var oldLength = _lengths[subArrayIndex];
                
                if (oldLength >= count)
                {
                    // reuse existed slots
                    _lengths[subArrayIndex] = count;
                    
                    // Copy data
                    var slice = new NativeSlice<T>(_data.AsArray(), offset, count);
                    for (var i = 0; i < count; i++)
                        slice[i] = collection[i];
                    
                    _freeSlots.RemoveAt(_freeSlots.Length - 1);
                    _freeSlotLengths.RemoveAt(_freeSlotLengths.Length - 1);
                    
                    return subArrayIndex;
                }
                
                // Need to expand - delete old slots and create new
                RemoveSubArrayInternal(subArrayIndex);
            }
            
            // create new subarray
            offset = _data.Length;
            subArrayIndex = _offsets.Length;
            
            _offsets.Add(offset);
            _lengths.Add(count);
            
            // packet adding data
            _data.ResizeUninitialized(_data.Length + count);
            var destSlice = new NativeSlice<T>(_data.AsArray(), offset, count);
            
            for (var i = 0; i < count; i++)
                destSlice[i] = collection[i];
            
            _totalElements += count;
            return subArrayIndex;
        }
        
        public void AddToSubArray(int subArrayIndex, T item)
        {
            CheckIndex(subArrayIndex);
            _version++;
            
            var offset = _offsets[subArrayIndex];
            var oldLength = _lengths[subArrayIndex];
            
            var isLast = (offset + oldLength) == _data.Length;
            
            if (isLast)
            {
                // just add to the end
                _data.Add(item);
            }
            else
            {
                // insert with data movement
                var insertIndex = offset + oldLength;
                _data.InsertRange(insertIndex, 1);
                _data[insertIndex] = item;
                
                // update offsets for all next subarrays
                for (var i = subArrayIndex + 1; i < _offsets.Length; i++)
                {
                    if (_offsets[i] >= insertIndex)
                        _offsets[i] += 1;
                }
            }

            _lengths[subArrayIndex] = oldLength + 1;
            _totalElements++;
        }
        
        public bool RemoveSubArray(int index)
        {
            CheckIndex(index);
            _version++;
            return RemoveSubArrayInternal(index);
        }
        
        private bool RemoveSubArrayInternal(int index)
        {
            var length = _lengths[index];
            if (length == 0) return false;
            
            // Mark for delete (will be deleted in defragmentation)
            _totalElements -= length;
            _lengths[index] = 0;
            _offsets[index] = -1;
            
            // Mark slot as free for reuse
            _freeSlots.Add(index);
            _freeSlotLengths.Add(length);
            
            return true;
        }
        
        public bool RemoveFromSubArray(int subArrayIndex, int elementIndex)
        {
            CheckIndex(subArrayIndex);
            _version++;
            
            var offset = _offsets[subArrayIndex];
            var length = _lengths[subArrayIndex];
            
            if (elementIndex < 0 || elementIndex >= length)
                throw new IndexOutOfRangeException();
            
            var absoluteIndex = offset + elementIndex;
            var isLast = (absoluteIndex + 1) == _data.Length;
            var isLastInSubArray = (elementIndex + 1) == length;
            
            if (isLast)
            {
                // Delete last element
                _data.RemoveAt(absoluteIndex);
            }
            else if (isLastInSubArray)
            {
                // Delete last element from subarray, nut not last in data
                for (var i = absoluteIndex; i < _data.Length - 1; i++)
                    _data[i] = _data[i + 1];
                
                _data.RemoveAt(_data.Length - 1);
                
                // update offsets
                for (var i = subArrayIndex + 1; i < _offsets.Length; i++)
                {
                    if (_offsets[i] > absoluteIndex)
                        _offsets[i] -= 1;
                }
            }
            else
            {
                // Delete array from middle
                for (var i = absoluteIndex; i < _data.Length - 1; i++)
                    _data[i] = _data[i + 1];
                
                _data.RemoveAt(_data.Length - 1);
                
                // Update offsets
                for (int i = subArrayIndex + 1; i < _offsets.Length; i++)
                {
                    _offsets[i] -= 1;
                }
            }
            
            _lengths[subArrayIndex] = length - 1;
            
            // If subarray is empty, delete it
            if (_lengths[subArrayIndex] == 0)
                RemoveSubArrayInternal(subArrayIndex);
            
            return true;
        }
        
        
        // Defragmentation (free deleted slots)
        public void Defragment()
        {
            if (_freeSlots.Length == 0) return;
            
            _version++;
            
            // Sort free slots
            var sortedFreeSlots = new NativeList<int>(_freeSlots.Length, Allocator.Temp);
            foreach (var freeSlot in _freeSlots)
                sortedFreeSlots.Add(freeSlot);
            sortedFreeSlots.Sort();
            
            // create new lists
            var newOffsets = new NativeList<int>(_offsets.Length - _freeSlots.Length, _allocator);
            var newLengths = new NativeList<int>(_lengths.Length - _freeSlots.Length, _allocator);
            var newData = new NativeList<T>(_data.Length, _allocator);
            
            var currentOffset = 0;
            var freeSlotIndex = 0;
            
            for (var i = 0; i < _offsets.Length; i++)
            {
                // Skip deleted slots
                if (freeSlotIndex < sortedFreeSlots.Length && sortedFreeSlots[freeSlotIndex] == i)
                {
                    freeSlotIndex++;
                    continue;
                }
                
                var offset = _offsets[i];
                var length = _lengths[i];
                
                newOffsets.Add(currentOffset);
                newLengths.Add(length);
                
                // Copy data
                for (var j = 0; j < length; j++)
                    newData.Add(_data[offset + j]);
                
                currentOffset += length;
            }
            
            // replace old lists to new
            _data.Dispose();
            _offsets.Dispose();
            _lengths.Dispose();
            
            _data = newData;
            _offsets = newOffsets;
            _lengths = newLengths;
            
            _freeSlots.Clear();
            _freeSlotLengths.Clear();
        }

        public NativeSlice<T> GetSlice(int index)
        {
            var offset = _offsets[index];
            var length = _lengths[index];
            return new NativeSlice<T>(_data.AsArray(), offset, length);
        }
        
        public T GetElement(int subArrayIndex, int elementIndex)
        {
            CheckIndex(subArrayIndex);
            var offset = _offsets[subArrayIndex];
            var length = _lengths[subArrayIndex];
            
            Debug.Assert(elementIndex >= 0 && elementIndex < length, "Out of range exception");
            
            return _data[offset + elementIndex];
        }
        public void SetElement(int subArrayIndex, int elementIndex, T value)
        {
            CheckIndex(subArrayIndex);
            var offset = _offsets[subArrayIndex];
            var length = _lengths[subArrayIndex];
            
            Debug.Assert(elementIndex >= 0 && elementIndex < length, "Out of range exception");
            
            _data[offset + elementIndex] = value;
        }
        
        public bool HasElements(int index)
        {
            if (index < 0 || index >= _offsets.Length)
                return false;
            
            return _lengths[index] > 0;
        }

        public void Clear()
        {
            _data.Clear();
            _offsets.Clear();
            _lengths.Clear();
            _freeSlots.Clear();
            _freeSlotLengths.Clear();
        }
        
        public int GetSubArrayLength(int index)
        {
            CheckIndex(index);
            return _lengths[index];
        }
        public int GetSubArrayOffset(int index)
        {
            CheckIndex(index);
            return _offsets[index];
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private void CheckInitialized()
        {
            if (!_data.IsCreated)
                throw new InvalidOperationException("NativeFlatList2 has not been initialized");
        }
        
        public void SortSubArray(int index)
        {
            CheckIndex(index);
            var slice = GetSlice(index);
            slice.Sort();
        }
        
        public Enumerator GetEnumerator()
        {
            return new Enumerator(this);
        }
        
        public struct Enumerator : IDisposable
        {
            private NativeFlatList2<T> _list2;
            private int _currentSubArray;
            private int _currentElement;
            private readonly int _savedVersion;
            
            public Enumerator(NativeFlatList2<T> list2)
            {
                _list2 = list2;
                _currentSubArray = -1;
                _currentElement = -1;
                _savedVersion = list2._version;
            }
            
            public bool MoveNext()
            {
                if (_list2._version != _savedVersion)
                    throw new InvalidOperationException("Collection was modified");
                
                if (_currentSubArray < 0)
                {
                    _currentSubArray = 0;
                    _currentElement = 0;
                }
                else
                {
                    _currentElement++;
                }
                
                while (_currentSubArray < _list2.SubArrayCount)
                {
                    if (_currentElement < _list2.GetSubArrayLength(_currentSubArray))
                        return true;
                    
                    _currentSubArray++;
                    _currentElement = 0;
                }
                
                return false;
            }
            
            public T Current
            {
                get
                {
                    if (_currentSubArray < 0 || _currentSubArray >= _list2.SubArrayCount)
                        throw new InvalidOperationException();
                    
                    return _list2.GetElement(_currentSubArray, _currentElement);
                }
            }
            
            public void Dispose() { }
        }
        
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private void CheckIndex(int index)
        {
            CheckInitialized();
            
            if (index < 0 || index >= _offsets.Length)
                throw new IndexOutOfRangeException($"Index {index} is out of range [0, {_offsets.Length})");
            
            if (_offsets[index] < 0)
                throw new InvalidOperationException($"SubArray at index {index} has been removed");
        }
    }
}