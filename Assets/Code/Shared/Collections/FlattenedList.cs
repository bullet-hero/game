using System;
using System.Collections.Generic;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // Jagged list but for Jobs
    public struct FlattenedList<T> : IDisposable where T : unmanaged
    {
        public NativeList<T> Data;
        public NativeList<int> Offsets;
        public NativeList<int> Lengths;

        public int SubArrayCount => Offsets.Length;

        public FlattenedList(Allocator allocator, int initialCapacityPerSubArray = 1)
            : this(1, allocator, initialCapacityPerSubArray) { }
        public FlattenedList(int initialCapacity, Allocator allocator, int initialCapacityPerSubArray = 1)
        {
            var totalInitialCapacity = initialCapacity * initialCapacityPerSubArray;
            Data = new NativeList<T>(totalInitialCapacity, allocator);
            Offsets = new NativeList<int>(initialCapacity, allocator);
            Lengths = new NativeList<int>(initialCapacity, allocator);
        }
        public FlattenedList(NativeList<T> data, NativeList<int> offsets, NativeList<int> lengths)
        {
            Data = data;
            Offsets = offsets;
            Lengths = lengths;
        }
        public void Dispose()
        {
            Data.Dispose();
            Offsets.Dispose();
            Lengths.Dispose();
        }

        public NativeSlice<T> GetSlice(int index)
        {
            var offset = Offsets[index];
            var length = Lengths[index];
            return new NativeSlice<T>(Data.AsArray(), offset, length);
        }
        
        public bool HasElements(int index) => Offsets[index] != 0;
        public T GetElement(int subArrayIndex, int elementIndex)
        {
            var offset = Offsets[subArrayIndex];
            return Data[offset + elementIndex];
        }
        
        public void AddSubArray(IReadOnlyList<T> collection)
        {
            var count = collection.Count;
            Offsets.Add(Data.Length);
            Lengths.Add(count);
            
            for (var i = 0; i < count; i++)
                Data.Add(collection[i]);
        }
        public void AddSubArray<TFrom>(IReadOnlyList<TFrom> collection, Func<TFrom, T> converter)
        {
            var count = collection.Count;
            Offsets.Add(Data.Length);
            Lengths.Add(count);
            
            for (var i = 0; i < count; i++)
                Data.Add(converter(collection[i]));
        }
    }
}