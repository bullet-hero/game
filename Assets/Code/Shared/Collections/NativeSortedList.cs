using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Unity.Collections;

namespace BH.Shared.Collections
{
    /// <summary>
    /// Native counterpart of System.Collections.Generic.SortedList&lt;TKey,TValue&gt;, but flat -
    /// a thin wrapper over a single NativeList&lt;Entry&gt; kept sorted ascending by Key at all
    /// times, instead of a tree/node-based structure. Lookup/insert-position resolve via binary
    /// search (O(log n)); Insert/Remove still shift the backing NativeList (O(n)), same trade-off
    /// System.Collections.Generic.SortedList makes.
    ///
    /// Intended for level-global keyframe timelines (one sorted sequence per level, e.g.
    /// Camera/Player/Themes/Events groups in LevelState) where TKey is the frame and TValue the
    /// keyframe payload - see root CLAUDE.md's "empty keyframe collections are valid data" note.
    /// </summary>
    [DebuggerDisplay("Length = {Length}")]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct NativeSortedList<TKey, TValue> : IEnumerable<NativeSortedList<TKey, TValue>.Entry>, IDisposable
        where TKey : unmanaged, IComparable<TKey> where TValue : unmanaged
    {
        [DebuggerDisplay("Key = {Key}, Value = {Value}")]
        public struct Entry
        {
            public TKey Key;
            public TValue Value;

            public Entry(TKey key, TValue value)
            {
                Key = key;
                Value = value;
            }
        }

        // Single flat backing store, kept sorted ascending by Entry.Key at all times.
        internal NativeList<Entry> Entries;

        public int Length
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Entries.Length;
        }
        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Entries.Capacity;
        }
        public bool IsCreated
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Entries.IsCreated;
        }

        public NativeSortedList(AllocatorManager.AllocatorHandle allocator)
            : this(NativeCollectionsValues.DefaultElementCapacity, allocator) { }

        public NativeSortedList(int capacity, AllocatorManager.AllocatorHandle allocator)
        {
            Entries = new NativeList<Entry>(capacity, allocator);
        }

        public void Dispose() => Entries.Dispose();
        public void Clear() => Entries.Clear();

        // ==================== positional access (nearest-keyframe / two-point interpolation) ====================

        /// <summary> Direct positional read, same contract as NativeList's own indexer. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Entry GetEntry(int index)
        {
            AssertIndex(index);
            return Entries[index];
        }

        /// <summary> Direct positional write - unlike the key-based `this[TKey]`/`Add`/`TryAdd`, this
        /// does NOT search for an insert position or validate sort order; overwriting Key here is the
        /// caller's responsibility to keep sorted. </summary>
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetEntry(int index, Entry value)
        {
            AssertIndex(index);
            Entries[index] = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TKey GetKeyAtIndex(int index)
        {
            AssertIndex(index);
            return Entries[index].Key;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public TValue GetValueAtIndex(int index)
        {
            AssertIndex(index);
            return Entries[index].Value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void SetValueAtIndex(int index, TValue value)
        {
            AssertIndex(index);
            var entry = Entries[index];
            entry.Value = value;
            Entries[index] = entry;
        }

        public NativeArray<Entry> AsArray() => Entries.AsArray();
        public NativeSlice<Entry> AsSlice() => new(Entries.AsArray());

        // ==================== key-based access (SortedList<TKey,TValue> surface) ====================

        public TValue this[TKey key]
        {
            get
            {
                var index = IndexOfKey(key);
                AssertFound(index, key);
                return Entries[index].Value;
            }
            set
            {
                var index = LowerBound(key);
                if (index < Entries.Length && Entries[index].Key.CompareTo(key) == 0)
                {
                    Entries[index] = new Entry(key, value);
                    return;
                }
                Entries.InsertRangeWithBeginEnd(index, index + 1);
                Entries[index] = new Entry(key, value);
            }
        }

        /// <summary> Inserts a new key/value pair keeping sort order. Throws if `key` already exists
        /// (matches System.Collections.Generic.SortedList.Add) - use TryAdd for the non-throwing form. </summary>
        public void Add(TKey key, TValue value)
        {
            var index = LowerBound(key);
            if (index < Entries.Length && Entries[index].Key.CompareTo(key) == 0)
                throw new ArgumentException($"An entry with key '{key}' already exists.");

            Entries.InsertRangeWithBeginEnd(index, index + 1);
            Entries[index] = new Entry(key, value);
        }

        public bool TryAdd(TKey key, TValue value)
        {
            var index = LowerBound(key);
            if (index < Entries.Length && Entries[index].Key.CompareTo(key) == 0)
                return false;

            Entries.InsertRangeWithBeginEnd(index, index + 1);
            Entries[index] = new Entry(key, value);
            return true;
        }

        public bool Remove(TKey key)
        {
            var index = IndexOfKey(key);
            if (index < 0) return false;

            Entries.RemoveAt(index);
            return true;
        }
        public void RemoveAt(int index)
        {
            AssertIndex(index);
            Entries.RemoveAt(index);
        }

        public bool ContainsKey(TKey key) => IndexOfKey(key) >= 0;

        public bool TryGetValue(TKey key, out TValue value)
        {
            var index = IndexOfKey(key);
            if (index < 0)
            {
                value = default;
                return false;
            }
            value = Entries[index].Value;
            return true;
        }

        /// <summary> Binary search for `key`; returns its index, or -1 if not present. </summary>
        public int IndexOfKey(TKey key)
        {
            var index = LowerBound(key);
            return index < Entries.Length && Entries[index].Key.CompareTo(key) == 0 ? index : -1;
        }

        /// <summary> First index whose Key is &gt;= `key` (std::lower_bound) - also the correct insert position. </summary>
        public int LowerBound(TKey key)
        {
            var lo = 0;
            var hi = Entries.Length;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (Entries[mid].Key.CompareTo(key) < 0) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }
        /// <summary> First index whose Key is &gt; `key` (std::upper_bound). </summary>
        public int UpperBound(TKey key)
        {
            var lo = 0;
            var hi = Entries.Length;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (Entries[mid].Key.CompareTo(key) <= 0) lo = mid + 1;
                else hi = mid;
            }
            return lo;
        }

        public Enumerator GetEnumerator() => new(Entries);

        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
        IEnumerator<Entry> IEnumerable<Entry>.GetEnumerator() => GetEnumerator();

        public struct Enumerator : IEnumerator<Entry>
        {
            private NativeArray<Entry>.Enumerator _enumerator;
            public Enumerator(NativeList<Entry> list) => _enumerator = list.AsArray().GetEnumerator();

            public bool MoveNext() => _enumerator.MoveNext();
            public void Reset() => _enumerator.Reset();
            public Entry Current => _enumerator.Current;
            object IEnumerator.Current => Current;
            public void Dispose() => _enumerator.Dispose();
        }

        // Assert

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertFound(int index, TKey key)
        {
            if (index < 0)
                throw new KeyNotFoundException($"Key '{key}' not found in the collection");
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertIndex(int index)
        {
            if (index < 0 || index >= Entries.Length)
                throw new IndexOutOfRangeException($"Index {index} is out of range [0, {Entries.Length})");
        }
    }
}
