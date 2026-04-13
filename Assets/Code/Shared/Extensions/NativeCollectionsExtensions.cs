using System.Runtime.CompilerServices;
using Unity.Burst;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using Unity.Jobs;

namespace BH.Shared.Extensions
{
    public static class NativeCollectionsExtensions
    {
        public static void Fill<T>(this NativeArray<T> array, T value) where T : unmanaged
        {
            for (var i = 0; i < array.Length; i++)
                array[i] = value;
        }

        public static void FillParallel<T>(this NativeArray<T> array, T value) where T : unmanaged
        {
            new FillJobParallel<T>
            {
                Array = array,
                Value = value
            }.Schedule(array.Length, 64).Complete();
        }

        [BurstCompile]
        private struct FillJobParallel<T> : IJobParallelFor where T : unmanaged
        {
            public NativeArray<T> Array;
            public T Value;

            public void Execute(int index)
            {
                Array[index] = Value;
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe ref T GetUnsafeRef<T>(this NativeReference<T> reference) where T : unmanaged
        {
            return ref *reference.GetUnsafePtr();
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static unsafe ref T GetUnsafeReadOnlyRef<T>(this NativeReference<T> reference) where T : unmanaged
        {
            return ref *reference.GetUnsafeReadOnlyPtr();
        }
    }
}