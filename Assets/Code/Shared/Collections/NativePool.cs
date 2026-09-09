using System;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // Hook used by NativePool<T, TPolicy> to create/reset/dispose pooled elements - a generic
    // struct instead of the Func<T>/Action<T> delegates UnityEngine.Pool.ObjectPool<T> uses,
    // since delegates are managed reference types that don't belong in a native/unmanaged,
    // Burst-friendly collection (same reasoning as NativeSortExtension.BinarySearch<T, U> taking
    // a generic U : IComparer<T> instead of a comparison delegate).
    public interface INativePoolPolicy<T> where T : unmanaged
    {
        T Create();
        void OnGet(ref T value);
        void OnRelease(ref T value);
        void OnDestroy(ref T value);
    }

    // No-op policy for when a pool just needs to recycle plain default-constructed values -
    // Create() returns default(T), and the Get/Release/Destroy hooks do nothing.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct DefaultPolicy<T> : INativePoolPolicy<T> where T : unmanaged
    {
        public T Create() => default;
        public void OnGet(ref T value) { }
        public void OnRelease(ref T value) { }
        public void OnDestroy(ref T value) { }
    }

    // Same Get/Release/Clear/CountAll/CountActive/CountInactive behavior as
    // UnityEngine.Pool.ObjectPool<T>, backed by one NativeList<T> (the inactive stack) instead of
    // a managed Stack<T>, and a generic TPolicy struct (see INativePoolPolicy<T>) instead of the
    // 4 create/get/release/destroy delegates.
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct NativePool<T, TPolicy> : IDisposable
        where T : unmanaged
        where TPolicy : unmanaged, INativePoolPolicy<T>
    {
        private NativeList<T> _inactive;
        private TPolicy _policy;

        public int CountAll { get; private set; }
        public int CountInactive
        {
            get => _inactive.Length;
        }
        public int CountActive => CountAll - CountInactive;
        
        public NativePool(TPolicy policy, int defaultCapacity, AllocatorManager.AllocatorHandle allocator)
        {
            _policy = policy;
            _inactive = new NativeList<T>(defaultCapacity, allocator);
            CountAll = 0;
        }
        public void Dispose()
        {
            Clear();
            _inactive.Dispose();
        }

        public T Get()
        {
            T value;
            if (_inactive.Length == 0)
            {
                value = _policy.Create();
                CountAll++;
            }
            else
            {
                var lastIndex = _inactive.Length - 1;
                value = _inactive[lastIndex];
                _inactive.RemoveAt(lastIndex);
            }

            _policy.OnGet(ref value);
            return value;
        }

        public void Release(T value)
        {
            _policy.OnRelease(ref value);
            _inactive.Add(value);
        }

        public void Clear()
        {
            for (var i = 0; i < _inactive.Length; i++)
            {
                var value = _inactive[i];
                _policy.OnDestroy(ref value);
            }

            _inactive.Clear();
            CountAll = 0;
        }
    }
}
