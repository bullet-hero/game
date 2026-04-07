using System;
using System.Collections.Generic;
using Unity.Collections;

namespace Core.Models.Values
{
    // Jagged array but for Jobs
    public struct FlattenedArray<T> : IDisposable where T : unmanaged
    {
        public NativeList<T> Data;
        public NativeArray<int> Offsets;
        public NativeArray<int> Lengths;

        public int SubArrayCount => Offsets.Length;

        public FlattenedArray(int length, Allocator allocator, float lengthPerSubArray = 2f)
        {
            var totalCapacity = (int)(length * lengthPerSubArray);
            Data = new NativeList<T>(totalCapacity, allocator);
            Offsets = new NativeArray<int>(length, allocator);
            Lengths = new NativeArray<int>(length, allocator);
        }
        public FlattenedArray(NativeList<T> data, NativeArray<int> offsets, NativeArray<int> lengths)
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
    }
}