using System;
using System.Collections.Generic;
using Core.Models.Values;

namespace Core.Extensions
{
    public static class FlattenedArrayExtensions
    {
        public static void MoveNext<T>(this FlattenedArray<T> array, IReadOnlyList<T> collection, 
            int index) where T : unmanaged
        {
            var count = collection.Count;
            array.Offsets[index] = array.Data.Length;
            array.Lengths[index] = count;
            
            for (var i = 0; i < count; i++)
                array.Data.Add(collection[i]);
        }
        public static void MoveNext<TFrom, TTo>(this FlattenedArray<TTo> array, IReadOnlyList<TFrom> collection,
            Func<TFrom, TTo> converter, int index) where TTo : unmanaged
        {
            var count = collection.Count;
            array.Offsets[index] = array.Data.Length;
            array.Lengths[index] = count;
            
            for (var i = 0; i < count; i++)
                array.Data.Add(converter(collection[i]));
        }
    }
}