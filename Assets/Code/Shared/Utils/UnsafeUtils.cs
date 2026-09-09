using System.Collections.Generic;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace BH.Shared.Utils
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static unsafe class UnsafeUtils
    {
        public static bool Equals<T>(NativeArray<T> src, int srcCount,
            NativeArray<T> dst, int dstCount)
            where T : unmanaged
        {
            if (srcCount != dstCount) return false;
            var byteCount = srcCount * UnsafeUtility.SizeOf<T>();
            
            var ptrSrc = src.GetUnsafeReadOnlyPtr();
            var ptrDst = dst.GetUnsafeReadOnlyPtr();
            return UnsafeUtility.MemCmp(ptrSrc, ptrDst, byteCount) == 0;
        }
        public static bool Equals<T>(NativeArray<T> src, int srcCount, NativeSlice<T> dst)
            where T : unmanaged
        {
            if (srcCount != dst.Length) return false;
            var byteCount = srcCount * UnsafeUtility.SizeOf<T>();
            
            var ptrSrc = src.GetUnsafeReadOnlyPtr();
            var ptrDst = dst.GetUnsafeReadOnlyPtr();
            return UnsafeUtility.MemCmp(ptrSrc, ptrDst, byteCount) == 0;
        }
        public static bool Equals<T>(NativeSlice<T> src, NativeSlice<T> dst)
            where T : unmanaged
        {
            if (src.Length != dst.Length) return false;
            var byteCount = src.Length * UnsafeUtility.SizeOf<T>();
            
            var ptrSrc = src.GetUnsafeReadOnlyPtr();
            var ptrDst = dst.GetUnsafeReadOnlyPtr();
            return UnsafeUtility.MemCmp(ptrSrc, ptrDst, byteCount) == 0;
        }

        public static bool Equals<T, TEqualityComparer>(NativeArray<T> src, int srcCount,
            NativeArray<T> dst, int dstCount, TEqualityComparer comparer = default)
            where T : unmanaged where TEqualityComparer : unmanaged, IEqualityComparer<T>
        {
            if (srcCount != dstCount) return false;
            
            var ptrSrc = (T*)src.GetUnsafeReadOnlyPtr();
            var ptrDst = (T*)dst.GetUnsafeReadOnlyPtr();
            
            for (var i = 0; i < srcCount; i++)
            {
                if (!comparer.Equals(ptrSrc[i], ptrDst[i]))
                    return false;
            }
            return true;
        }
        public static bool Equals<T, TEqualityComparer>(NativeArray<T> src, int srcCount,
            NativeSlice<T> dst, TEqualityComparer comparer = default)
            where T : unmanaged where TEqualityComparer : unmanaged, IEqualityComparer<T>
        {
            if (srcCount != dst.Length) return false;
            
            var ptrSrc = (T*)src.GetUnsafeReadOnlyPtr();
            var ptrDst = (T*)dst.GetUnsafeReadOnlyPtr();
            
            for (var i = 0; i < srcCount; i++)
            {
                if (!comparer.Equals(ptrSrc[i], ptrDst[i]))
                    return false;
            }
            return true;
        }
        public static bool Equals<T, TEqualityComparer>(NativeSlice<T> src, NativeSlice<T> dst,
            TEqualityComparer comparer = default)
            where T : unmanaged where TEqualityComparer : unmanaged, IEqualityComparer<T>
        {
            if (src.Length != dst.Length) return false;
            
            var ptrSrc = (T*)src.GetUnsafeReadOnlyPtr();
            var ptrDst = (T*)dst.GetUnsafeReadOnlyPtr();
            
            for (var i = 0; i < src.Length; i++)
            {
                if (!comparer.Equals(ptrSrc[i], ptrDst[i]))
                    return false;
            }
            return true;
        }
    }
}