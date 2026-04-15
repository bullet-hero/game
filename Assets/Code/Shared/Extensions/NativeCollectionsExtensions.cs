using System.Runtime.CompilerServices;
using BH.Shared.Collections;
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

        public static FixedBitArray64 Create(
            bool b00, bool b01, bool b02, bool b03, bool b04, bool b05, bool b06, bool b07,
            bool b08, bool b09, bool b10, bool b11, bool b12, bool b13, bool b14, bool b15,
            bool b16, bool b17, bool b18, bool b19, bool b20, bool b21, bool b22, bool b23,
            bool b24, bool b25, bool b26, bool b27, bool b28, bool b29, bool b30, bool b31,
            bool b32, bool b33, bool b34, bool b35, bool b36, bool b37, bool b38, bool b39,
            bool b40, bool b41, bool b42, bool b43, bool b44, bool b45, bool b46, bool b47,
            bool b48, bool b49, bool b50, bool b51, bool b52, bool b53, bool b54, bool b55,
            bool b56, bool b57, bool b58, bool b59, bool b60, bool b61, bool b62, bool b63)
        {
            var value = 0UL;
    
            if (b00) value |= 1UL << 0;
            if (b01) value |= 1UL << 1;
            if (b02) value |= 1UL << 2;
            if (b03) value |= 1UL << 3;
            if (b04) value |= 1UL << 4;
            if (b05) value |= 1UL << 5;
            if (b06) value |= 1UL << 6;
            if (b07) value |= 1UL << 7;
            if (b08) value |= 1UL << 8;
            if (b09) value |= 1UL << 9;
            if (b10) value |= 1UL << 10;
            if (b11) value |= 1UL << 11;
            if (b12) value |= 1UL << 12;
            if (b13) value |= 1UL << 13;
            if (b14) value |= 1UL << 14;
            if (b15) value |= 1UL << 15;
            if (b16) value |= 1UL << 16;
            if (b17) value |= 1UL << 17;
            if (b18) value |= 1UL << 18;
            if (b19) value |= 1UL << 19;
            if (b20) value |= 1UL << 20;
            if (b21) value |= 1UL << 21;
            if (b22) value |= 1UL << 22;
            if (b23) value |= 1UL << 23;
            if (b24) value |= 1UL << 24;
            if (b25) value |= 1UL << 25;
            if (b26) value |= 1UL << 26;
            if (b27) value |= 1UL << 27;
            if (b28) value |= 1UL << 28;
            if (b29) value |= 1UL << 29;
            if (b30) value |= 1UL << 30;
            if (b31) value |= 1UL << 31;
            if (b32) value |= 1UL << 32;
            if (b33) value |= 1UL << 33;
            if (b34) value |= 1UL << 34;
            if (b35) value |= 1UL << 35;
            if (b36) value |= 1UL << 36;
            if (b37) value |= 1UL << 37;
            if (b38) value |= 1UL << 38;
            if (b39) value |= 1UL << 39;
            if (b40) value |= 1UL << 40;
            if (b41) value |= 1UL << 41;
            if (b42) value |= 1UL << 42;
            if (b43) value |= 1UL << 43;
            if (b44) value |= 1UL << 44;
            if (b45) value |= 1UL << 45;
            if (b46) value |= 1UL << 46;
            if (b47) value |= 1UL << 47;
            if (b48) value |= 1UL << 48;
            if (b49) value |= 1UL << 49;
            if (b50) value |= 1UL << 50;
            if (b51) value |= 1UL << 51;
            if (b52) value |= 1UL << 52;
            if (b53) value |= 1UL << 53;
            if (b54) value |= 1UL << 54;
            if (b55) value |= 1UL << 55;
            if (b56) value |= 1UL << 56;
            if (b57) value |= 1UL << 57;
            if (b58) value |= 1UL << 58;
            if (b59) value |= 1UL << 59;
            if (b60) value |= 1UL << 60;
            if (b61) value |= 1UL << 61;
            if (b62) value |= 1UL << 62;
            if (b63) value |= 1UL << 63;

            var result = new FixedBitArray64(value);
            return result;
        }
    }
}