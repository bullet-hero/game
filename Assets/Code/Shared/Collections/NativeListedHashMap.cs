using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Collections;
using Unity.Collections.LowLevel.Unsafe;

namespace BH.Shared.Collections
{
    // [NativeContainer]
    // [NativeContainerSupportsMinMaxWriteRestriction]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public unsafe struct NativeListedHashMap<TKey, TValue> : IEnumerable<TValue>, IDisposable
        where TKey : unmanaged, IEquatable<TKey> where TValue : unmanaged
    {
        internal NativeHashMap<TKey, int> Map;
        internal NativeFlattenedList<TValue> Values;

        public int Count
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Map.Count;
        }

        public int TotalElements
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Values.TotalElements;
        }

        /// <summary> Defragmentation for lists (call Defragment at 30%+, ratio > 0.3f) </summary>
        public float DefragmentRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Values.DefragmentRatio;
        }

        /// <summary> Defragmentation for elements </summary>
        public float DefragmentElementsRatio
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Values.DefragmentElementsRatio;
        }

        /// <summary> Share of dead sub-lists at which <see cref="Remove"/> compacts on its own. </summary>
        public const float AutoDefragmentRatio = 0.3f;

        public NativeListedHashMap(AllocatorManager.AllocatorHandle allocator) : this(
            NativeCollectionsValues.DefaultListsCapacity,
            NativeCollectionsValues.DefaultElementCapacity, allocator)
        {
        }

        public NativeListedHashMap(int listsCapacity, AllocatorManager.AllocatorHandle allocator) : this(listsCapacity,
            NativeCollectionsValues.DefaultElementCapacity, allocator)
        {
        }

        public NativeListedHashMap(int listsCapacity, int elementCapacity, AllocatorManager.AllocatorHandle allocator)
        {
            Map = new NativeHashMap<TKey, int>(listsCapacity, allocator);
            Values = new NativeFlattenedList<TValue>(listsCapacity, elementCapacity, allocator);
        }

        public void Dispose()
        {
            Map.Dispose();
            Values.Dispose();
        }

        // FOR A LIFETIME BOUNDARY, NEVER FOR A REMOVAL. Remove already defragments on its own past
        // AutoDefragmentRatio, and that one deliberately does NOT shrink: the structure is still in
        // use, so a capacity handed back is one the next Add pays to take again. This is the other
        // case - the level it was filled for is gone, and what it reserved is a floor under the whole
        // session. The Map is trimmed as well as the values, since a hashmap grown for fifty
        // thousand keys keeps its buckets when it empties.

        /// <summary> Hands back everything reserved beyond what is held. Invalidates every live
        /// enumerator, and is not worth calling unless something has actually been removed. </summary>
        /// <summary> Reserves room for <paramref name="lists"/> keys and <paramref name="elements"/>
        /// elements of flat storage - see <see cref="NativeFlattenedList{T}.EnsureCapacity"/>. </summary>
        public void EnsureCapacity(int lists, int elements)
        {
            if (lists > Map.Capacity) Map.Capacity = lists;
            Values.EnsureCapacity(lists, elements);
        }

        public void TrimExcess()
        {
            // Values.TrimExcess() would renumber the sub-lists behind the Map's back - only this
            // class's own Defragment rewrites key -> listIndex alongside the move.
            Defragment(shrinkValidCapacities: true);

            Values.Data.TrimExcess();
            Values.SubLists.TrimExcess();
            Map.TrimExcess();
        }

        public bool ContainsKey(TKey key) => Map.ContainsKey(key);

        public NativeSlice<TValue> GetSlice(TKey key)
        {
            var index = Map[key];
            var slice = Values.GetSlice(index);
            return slice;
        }

        public void SetSlice(TKey key, NativeSlice<TValue> slice)
        {
            var index = Map[key];
            Values.SetRange(index, slice);
        }

        public bool TryGetSlice(TKey key, out NativeSlice<TValue> slice)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                slice = default;
                return false;
            }

            return Values.TryGetSlice(index, out slice);
        }

        public bool TrySetSlice(TKey key, NativeSlice<TValue> slice)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                return false;
            }

            Values.SetRange(index, slice);
            return true;
        }

        /// <summary> Bumped by every structural change - see <see cref="AsDataArray"/>. </summary>
        public int DataVersion
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Values.Version;
        }

        /// <summary>
        /// The flat storage every key's slice is a window into. A key's element `i` sits at
        /// <c>GetOffset(key) + i</c>, but only while <see cref="DataVersion"/> is unchanged - cache
        /// that version next to any resolved index and re-resolve when they diverge. Lets a job
        /// write per-element with a plain indexed store instead of a hash lookup per write.
        /// </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeArray<TValue> AsDataArray() => Values.AsDataArray();

        public SubList GetSubList(TKey key) => Values.GetSubList(Map[key]);
        public int GetLength(TKey key) => Values.GetLength(Map[key]);
        public int GetCapacity(TKey key) => Values.GetCapacity(Map[key]);
        public int GetOffset(TKey key) => Values.GetOffset(Map[key]);

        public bool TryGetSubList(TKey key, out SubList subList)
        {
            if (Map.TryGetValue(key, out var index))
            {
                subList = Values.GetSubList(index);
                return true;
            }

            subList = default;
            return false;
        }

        public bool TryGetLength(TKey key, out int length)
        {
            if (Map.TryGetValue(key, out var index))
            {
                length = Values.GetLength(index);
                return true;
            }

            length = 0;
            return false;
        }

        public bool TryGetCapacity(TKey key, out int capacity)
        {
            if (Map.TryGetValue(key, out var index))
            {
                capacity = Values.GetCapacity(index);
                return true;
            }

            capacity = 0;
            return false;
        }

        public bool TryGetOffset(TKey key, out int offset)
        {
            if (Map.TryGetValue(key, out var index))
            {
                offset = Values.GetOffset(index);
                return true;
            }

            offset = 0;
            return false;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TValue GetElement(TKey key, int elementIndex) => Values.GetElement(Map[key], elementIndex);

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetElement(TKey key, int elementIndex, TValue value) =>
            Values.SetElement(Map[key], elementIndex, value);

        public bool TryGetElement(TKey key, int elementIndex, out TValue value)
        {
            if (Map.TryGetValue(key, out var index))
                return Values.TryGetElement(index, elementIndex, out value);

            value = default;
            return false;
        }

        public bool TrySetElement(TKey key, int elementIndex, TValue value)
        {
            if (Map.TryGetValue(key, out var index))
                return Values.TrySetElement(index, elementIndex, value);

            return false;
        }

        public void Clear()
        {
            Map.Clear();
            Values.Clear();
        }

        public TValue this[TKey key, int elementIndex]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetElement(key, elementIndex);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => SetElement(key, elementIndex, value);
        }

        public NativeSlice<TValue> this[TKey key]
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => GetSlice(key);
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            set => SetSlice(key, value);
        }

        public void Add(TKey key, TValue value)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                index = Values.SubListsCount; // NOT Map.Count - dead slots keep the two apart until Defragment
                Map.Add(key, index);
                Values.AddSubList(0, Values.ElementCapacity, NativeArrayOptions.UninitializedMemory);
            }

            Values.Add(index, value);
        }

        public void AddRange(TKey key)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                index = Values.SubListsCount;
                Map.Add(key, index);
                Values.AddSubList();
            }
        }

        public void AddRange(TKey key, NativeSlice<TValue> slice)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                index = Values.SubListsCount;
                Map.Add(key, index);
                Values.AddSubList(slice);
            }
            else
            {
                Values.AddRange(index, slice);
            }
        }

        public void AddRange(TKey key, ReadOnlySpan<TValue> span)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                index = Values.SubListsCount;
                Map.Add(key, index);
                Values.AddSubList(span);
            }
            else
            {
                Values.AddRange(index, span);
            }
        }

        public void AddRange(TKey key, IEnumerable<TValue> enumerable, int count)
        {
            if (!Map.TryGetValue(key, out var index))
            {
                index = Values.SubListsCount;
                Map.Add(key, index);
                Values.AddSubList(enumerable, count);
            }
            else
            {
                Values.AddRange(index, enumerable, count);
            }
        }

        public void AddNoResize(TKey key, TValue value)
        {
            AssertKey(key);
            Values.AddNoResize(Map[key], value);
        }

        // Removing one key must not renumber every other key. The previous implementation erased the
        // sub-list physically (RemoveListAt: memmove of every later element, plus an offset fixup per
        // later sub-list) and then walked the WHOLE key set to decrement each index above it - so a
        // single removal cost O(keys + elements), and a frame dropping N entries cost O(N * keys).
        // That is what made mass inframe-object teardown (marching-ants dashes, generated objects)
        // stall for hundreds of milliseconds.
        //
        // Instead the sub-list is only marked dead, which leaves every other key's index untouched,
        // and the accumulated dead slots are compacted in one pass once they cross
        // AutoDefragmentRatio - amortized O(1) per removal. Defragment DOES renumber, but a
        // SubList/NativeSlice read out of this map was already only valid until the next structural
        // change (the old Remove moved the data too), so the contract is unchanged.

        /// <summary> Removes the key together with its whole value list. </summary>
        public bool Remove(TKey key)
        {
            if (!Map.TryGetValue(key, out var index))
                return false;

            Values.SetInvalid(index);
            Map.Remove(key);

            if (Values.DefragmentRatio > AutoDefragmentRatio)
                Defragment();
            return true;
        }

        public void RemoveLastElement(TKey key)
        {
            AssertKey(key);
            var index = Map[key];
            Values.RemoveLast(index);
        }

        public void RemoveAt(TKey key, int elementIndex)
        {
            AssertKey(key);
            Values.RemoveAt(Map[key], elementIndex);
        }

        public void RemoveAtSwapBack(TKey key, int elementIndex)
        {
            AssertKey(key);
            Values.RemoveAtSwapBack(Map[key], elementIndex);
        }

        public void RemoveRange(TKey key, int elementIndex, int count)
        {
            AssertKey(key);
            Values.RemoveRange(Map[key], elementIndex, count);
        }

        public void RemoveRangeSwapBack(TKey key, int elementIndex, int count)
        {
            AssertKey(key);
            Values.RemoveRangeSwapBack(Map[key], elementIndex, count);
        }

        public void Defragment(bool shrinkValidCapacities = false)
        {
            if (Values.SubListsCount == 0) return;

            Values.VersionRef.Value++; // renumbers every sub-list, so any live enumerator must fail fast

            var keys = Map.GetKeyArray(Allocator.Temp);
            var indexToKey = new NativeArray<TKey>(Values.SubListsCount, Allocator.Temp);
            var hasKey = new NativeArray<bool>(Values.SubListsCount, Allocator.Temp);
            foreach (var key in keys)
            {
                var idx = Map[key];
                indexToKey[idx] = key;
                hasKey[idx] = true;
            }

            keys.Dispose();

            var writeIndex = 0;
            var dataWriteOffset = 0;
            var newMap = new NativeHashMap<TKey, int>(Map.Count, Allocator.Temp);

            for (var readIndex = 0; readIndex < Values.SubListsCount; readIndex++)
            {
                var subList = Values.SubLists[readIndex];
                if (!subList.IsValid()) continue;

                var newCapacity = shrinkValidCapacities ? subList.Length : subList.Capacity;

                if (dataWriteOffset != subList.Offset)
                {
                    var elementSize = UnsafeUtility.SizeOf<TValue>();
                    var srcPtr = (byte*)Values.Data.GetUnsafePtr() + subList.Offset * elementSize;
                    var dstPtr = (byte*)Values.Data.GetUnsafePtr() + dataWriteOffset * elementSize;
                    var bytesToCopy = subList.Length * elementSize;
                    UnsafeUtility.MemMove(dstPtr, srcPtr, bytesToCopy);
                }

                Values.SubLists[writeIndex] = new SubList(dataWriteOffset, subList.Length, newCapacity);

                if (hasKey[readIndex]) // O(1) via the reverse index->key table, not a linear key scan
                    newMap.Add(indexToKey[readIndex], writeIndex);

                dataWriteOffset += newCapacity;
                writeIndex++;
            }

            indexToKey.Dispose();
            hasKey.Dispose();

            Map.Clear();
            foreach (var kv in newMap)
                Map.Add(kv.Key, kv.Value);
            newMap.Dispose();

            Values.SubLists.Length = writeIndex;
            Values.Data.Length = dataWriteOffset;

            Values.ValidListsCount = writeIndex;
            Values.InvalidListsCount = 0;
        }

        public NativeFlattenedList<TValue>.Enumerator GetEnumerator() => new(Values);

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        IEnumerator<TValue> IEnumerable<TValue>.GetEnumerator() => GetEnumerator();

        // Assert

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS")]
        private void AssertKey(TKey key)
        {
            if (!Map.ContainsKey(key))
                throw new IndexOutOfRangeException($"Key '{key}' does not exist in the collection");
        }
    }
}