using System;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // Sorted array plus a max-end segment tree; Add appends and marks unsorted, Query builds if pending.
    // Not a prefix max: one level-wide object (a background) pins the running maximum, so it scans.
    // Copied into jobs: nothing derived lives in a plain field (NATIVE_COLLECTIONS.md).

    /// <summary>
    /// Maps a point on a timeline to every value whose half-open span was registered as covering it.
    /// Cheap to query, cheap to edit, and Burst-friendly - all storage is native.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct NativeIntervalIndex<TValue> : IDisposable
        where TValue : unmanaged, IEquatable<TValue>
    {
        /// <summary> One registered span. Both ends are INCLUSIVE - the caller converts. </summary>
        public struct Entry
        {
            public int From;
            public int To;
            public TValue Value;

            public Entry(int from, int to, TValue value)
            {
                From = from;
                To = to;
                Value = value;
            }
        }

        // Sorted by From once Build has run. Held as the entries themselves rather than as indices
        // into a second array: a query reads From and To of everything it visits, so splitting them
        // would cost a second cache line per visit to save nothing.
        internal NativeList<Entry> Entries;

        // Implicit perfect binary tree: Maxima[1] is the root, Maxima[LeafBase + i] is Entries[i].To.
        // Padded to a power of two with int.MinValue leaves, which prune immediately.
        internal NativeList<int> Maxima;

        // Value -> its own span, so Remove and Update can find their entry by binary search instead
        // of by scanning. This is the half that made the old structure's removal linear.
        internal NativeHashMap<TValue, SpanBounds> Spans;

        // 1 while Entries is ordered by From and Maxima describes it. A NativeReference rather than
        // a bool for the reason above - a copy in a job has to see the same answer.
        internal NativeReference<int> SortedFlag;

        /// <summary> Index of the first leaf in <see cref="Maxima"/>, i.e. how many leaves the
        /// padded tree has. Derived rather than stored, so a copy cannot hold a stale one. </summary>
        internal int LeafBase => Maxima.Length >> 1;

        internal bool Sorted
        {
            get => SortedFlag.Value != 0;
            set => SortedFlag.Value = value ? 1 : 0;
        }

        /// <summary> A value's own span, kept beside it so a removal need not scan for one. </summary>
        internal struct SpanBounds
        {
            public int From;
            public int To;

            public SpanBounds(int from, int to)
            {
                From = from;
                To = to;
            }
        }

        public NativeIntervalIndex(int initialCapacity, Allocator allocator)
        {
            Entries = new NativeList<Entry>(initialCapacity, allocator);
            Maxima = new NativeList<int>(NextPowerOfTwo(initialCapacity) * 2, allocator);
            Spans = new NativeHashMap<TValue, SpanBounds>(initialCapacity, allocator);

            SortedFlag = new NativeReference<int>(allocator);
            SortedFlag.Value = 1;
        }

        public int Count => Entries.Length;

        /// <summary> Whether <paramref name="value"/> is registered at all. </summary>
        public bool Contains(TValue value) => Spans.ContainsKey(value);

        // APPENDS, and the append is what makes a level load linear: the entries arrive in whatever
        // order the objects were authored in, so inserting each one in place would memmove the whole
        // array per object. The sort is deferred to Build, which the loader calls once.

        /// <summary> Registers a span. Both ends inclusive. Re-adding a value replaces its span. </summary>
        public void Add(int from, int to, TValue value)
        {
            if (Spans.ContainsKey(value)) Remove(value);

            Entries.Add(new Entry(from, to, value));
            Spans[value] = new SpanBounds(from, to);
            Sorted = false;
        }

        // In place, once per dragged frame: remove and re-insert at the sorted position instead of
        // marking dirty, so nothing is sorted or partitioned.

        /// <summary> Re-points an already-registered value at a new span. </summary>
        public void Update(int from, int to, TValue value)
        {
            if (!Sorted)
            {
                // Nothing is in place yet, so there is no cheaper path than the ordinary one and
                // pretending otherwise would only sort earlier than the caller asked for.
                Add(from, to, value);
                return;
            }

            if (!Spans.TryGetValue(value, out var previous))
            {
                Add(from, to, value);
                return;
            }

            var index = IndexOf(previous.From, value);
            if (index < 0)
            {
                Add(from, to, value);
                return;
            }

            Entries.RemoveRange(index, 1);

            // The position is resolved AFTER the removal and used once: resolving it twice around
            // the insertion would search an array the insertion had already moved.
            var position = UpperBound(from);
            Entries.InsertRange(position, 1);
            Entries[position] = new Entry(from, to, value);

            Spans[value] = new SpanBounds(from, to);

            // Only the leaves between the old and new position can change, so refresh just that span
            // (a full pass costs milliseconds per edit at 20 000 entries; NATIVE_COLLECTIONS.md).
            RefreshMaxima(position < index ? position : index, position < index ? index : position);
        }

        /// <summary> Drops a value's span. Does nothing for a value that has none. </summary>
        public void Remove(TValue value)
        {
            if (!Spans.TryGetValue(value, out var span)) return;

            Spans.Remove(value);

            var index = Sorted ? IndexOf(span.From, value) : ScanFor(value);
            if (index < 0) return;

            Entries.RemoveRange(index, 1);

            // Everything behind the hole shifted down by one, and nothing in front of it moved.
            if (Sorted) RefreshMaxima(index, Entries.Length);
        }

        public void Clear()
        {
            Entries.Clear();
            Maxima.Clear();
            Spans.Clear();
            Sorted = true;
        }

        /// <summary> Sorts whatever was appended and rebuilds the maxima. Idempotent. </summary>
        public void Build()
        {
            if (Sorted) return;

            Entries.Sort(new ByFrom());
            Sorted = true;
            RebuildMaxima();
        }

        // Builds first when anything is pending, which is the contract the interval tree had: a
        // caller that forgets Build gets a slow query rather than a wrong answer.

        // CLEARS the result first, which is the contract NativeQuickIntervalTree's own NativeList
        // overload had and every call site was written against - BuildIdsJob queries into a scratch
        // list it reuses every frame and never clears itself.

        /// <summary> Every value whose span covers <paramref name="point"/>, written into
        /// <paramref name="results"/>. Order is not part of the contract. </summary>
        public void Query(int point, ref NativeList<TValue> results)
        {
            results.Clear();

            if (!Sorted) Build();
            if (Entries.Length == 0) return;

            // Depth of the padded tree plus one, which is the deepest the stack below can go.
            var height = 2;
            for (var leaves = LeafBase; leaves > 1; leaves >>= 1) height++;

            Span<int> stack = stackalloc int[height * 2];
            var top = 0;
            stack[top++] = 1;

            while (top > 0)
            {
                var node = stack[--top];

                // Nothing under here reaches the point: every span in this subtree ends before it.
                if (Maxima[node] < point) continue;

                if (node >= LeafBase)
                {
                    var index = node - LeafBase;
                    if (index >= Entries.Length) continue;

                    var entry = Entries[index];
                    if (entry.From <= point && point <= entry.To) results.Add(entry.Value);
                    continue;
                }

                var left = node * 2;
                var right = left + 1;

                // The subtree is sorted by From, so its leftmost entry is its minimum: if that one
                // starts after the point, nothing to the right of it can start before it either.
                if (LeftmostFrom(left) <= point) stack[top++] = left;
                if (LeftmostFrom(right) <= point) stack[top++] = right;
            }
        }

        public void Dispose()
        {
            Entries.Dispose();
            Maxima.Dispose();
            Spans.Dispose();
            SortedFlag.Dispose();
        }

        // The From of the first leaf under a node. Walking left children is cheaper than storing a
        // second array of minima: the array is sorted, so the leftmost leaf IS the minimum, and the
        // walk is one shift per level with no memory touched until the bottom.
        private int LeftmostFrom(int node)
        {
            while (node < LeafBase) node *= 2;

            var index = node - LeafBase;
            return index < Entries.Length ? Entries[index].From : int.MaxValue;
        }

        // First index whose From is greater than the argument - i.e. where a new entry with that
        // From belongs if it is to sit after every entry that already shares it.
        private int UpperBound(int from)
        {
            var low = 0;
            var high = Entries.Length;

            while (low < high)
            {
                var middle = (low + high) / 2;
                if (Entries[middle].From <= from) low = middle + 1;
                else high = middle;
            }

            return low;
        }

        // Locates one value inside the run of entries sharing its From. The run is what a set of
        // objects materialized from one prefab placement looks like - they share a span exactly -
        // so it is scanned rather than assumed to be one element long.
        private int IndexOf(int from, TValue value)
        {
            var low = 0;
            var high = Entries.Length;

            while (low < high)
            {
                var middle = (low + high) / 2;
                if (Entries[middle].From < from) low = middle + 1;
                else high = middle;
            }

            for (var i = low; i < Entries.Length && Entries[i].From == from; i++)
                if (Entries[i].Value.Equals(value))
                    return i;

            return -1;
        }

        // The unsorted path's own lookup. Only reachable between an Add and the next Build, where
        // there is no order to binary search through.
        private int ScanFor(TValue value)
        {
            for (var i = 0; i < Entries.Length; i++)
                if (Entries[i].Value.Equals(value))
                    return i;

            return -1;
        }

        // The whole tree, for when its SHAPE changed - a leaf count crossing a power of two reseats
        // every node, so there is nothing to patch. One linear pass of int maxima, which is what the
        // recursive median partition it replaced cost twenty times over.
        private void RebuildMaxima()
        {
            var leaves = NextPowerOfTwo(Entries.Length);
            var required = leaves * 2;
            if (Maxima.Length != required) Maxima.Resize(required, NativeArrayOptions.UninitializedMemory);

            for (var i = 0; i < leaves; i++)
                Maxima[leaves + i] = i < Entries.Length ? Entries[i].To : int.MinValue;

            for (var node = leaves - 1; node >= 1; node--)
            {
                var left = Maxima[node * 2];
                var right = Maxima[node * 2 + 1];
                Maxima[node] = left > right ? left : right;
            }

            Maxima[0] = int.MinValue;
        }

        // Patch for an unchanged shape: rewrite the leaves in range, then each level of ancestors.
        // Falls back to the full pass when the leaf count moved.
        private void RefreshMaxima(int firstIndex, int lastIndex)
        {
            if (NextPowerOfTwo(Entries.Length) != LeafBase)
            {
                RebuildMaxima();
                return;
            }

            if (firstIndex < 0) firstIndex = 0;
            if (lastIndex >= LeafBase) lastIndex = LeafBase - 1;
            if (firstIndex > lastIndex) return;

            for (var i = firstIndex; i <= lastIndex; i++)
                Maxima[LeafBase + i] = i < Entries.Length ? Entries[i].To : int.MinValue;

            var left = (LeafBase + firstIndex) >> 1;
            var right = (LeafBase + lastIndex) >> 1;

            while (left >= 1)
            {
                for (var node = left; node <= right; node++)
                {
                    var a = Maxima[node * 2];
                    var b = Maxima[node * 2 + 1];
                    Maxima[node] = a > b ? a : b;
                }

                left >>= 1;
                right >>= 1;
            }
        }

        private static int NextPowerOfTwo(int value)
        {
            if (value <= 1) return 1;

            var result = 1;
            while (result < value) result <<= 1;
            return result;
        }

        private struct ByFrom : System.Collections.Generic.IComparer<Entry>
        {
            public int Compare(Entry x, Entry y) => x.From.CompareTo(y.From);
        }
    }
}
