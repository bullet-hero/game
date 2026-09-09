using Unity.Collections;

namespace BH.Shared.Collections
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public static class NativeArrayUtils
    {
        /// <summary>
        /// Reallocates <paramref name="array"/> to <paramref name="length"/>, keeping the first
        /// min(old, new) elements and disposing the old allocation. No-op when the length already
        /// matches. Used by the per-frame pools, which change size while a level is running
        /// (see LevelFrameState.EnsureCapacity) - not a per-frame operation.
        /// </summary>
        public static void Resize<T>(ref NativeArray<T> array, int length,
            Allocator allocator = Allocator.Persistent) where T : unmanaged
        {
            if (array.IsCreated && array.Length == length) return;

            var next = new NativeArray<T>(length, allocator);
            if (array.IsCreated)
            {
                var copyLength = length < array.Length ? length : array.Length;
                NativeArray<T>.Copy(array, next, copyLength);
                array.Dispose();
            }
            array = next;
        }
    }
}
