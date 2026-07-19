using System;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;
using UnityEngine.Assertions;

namespace Shared.Unity.Collections
{
    public static unsafe class UnsafeCollectionsExtensions
    {
        // https://discussions.unity.com/t/how-to-get-ref-tvalue-from-native-unsafehashmap/923794/4

        public static ref TValue GetUnsafeRefValue<TKey, TValue>(
            this ref NativeHashMap<TKey, TValue> hashMap, in TKey key)
            where TValue : unmanaged where TKey : unmanaged, IEquatable<TKey>
        {
            ref var data = ref hashMap.m_Data;
            var idx = data->Find(key);
            Assert.IsFalse(idx == -1);

            return ref UnsafeUtility.ArrayElementAsRef<TValue>(data->Ptr, idx);
        }
        public static ref TValue GetUnsafeRefValue<TKey, TValue>(
            this ref UnsafeHashMap<TKey, TValue> hashMap, in TKey key)
            where TValue : unmanaged where TKey : unmanaged, IEquatable<TKey>
        {
            ref var data = ref hashMap.m_Data;
            var idx = data.Find(key);
            Assert.IsFalse(idx == -1);

            return ref UnsafeUtility.ArrayElementAsRef<TValue>(data.Ptr, idx);
        }
    }
}