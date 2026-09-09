using System;
using Unity.Collections;

namespace BH.Shared.Collections
{
    // WHICH VALUES COVER FRAME N, answered by a sorted array plus a max-end segment tree, and it
    // exists because the interval tree it replaced could not be edited. NativeQuickIntervalTree is
    // a centered tree built by recursive median partitioning: every Add marks it dirty and the next
    // Query rebuilds ALL of it. Measured on 20 000 intervals, the shape of a real heavy level, in
    // the Editor with Burst off - which is the configuration an author edits in:
    //
    //   one rebuild            ~28 ms      (~22 ms of it the node pass, ~6 ms the sort)
    //   one Remove             ~0.8 ms     (it answers a removal by scanning every interval)
    //   one Query              ~0.006 ms
    //
    // The timeline commits an operation per dragged FRAME, so trimming a clip on a heavy level paid
    // ~23 ms per frame of the drag for a query worth six microseconds. Nothing about that is the
    // tree's fault: it is a batch structure being asked to behave like a mutable one.
    //
    // WHAT THIS DOES INSTEAD. Entries are held sorted by From, and a max-of-To segment tree over
    // that array is what makes a point query output-sensitive: a subtree whose maximum To is below
    // the frame holds nothing that covers it, and a subtree whose leftmost From is above the frame
    // holds nothing either, so a query descends only where an answer can be. Updating one entry's
    // span is a binary search, a memmove and a linear pass over the maxima - no sort, no partition,
    // no recursion over the whole set.
    //
    // A PREFIX MAX WOULD HAVE BEEN SIMPLER AND IS WRONG HERE. "Sorted by start, keep a running
    // maximum end, walk back until the maximum drops below the frame" is the usual shortcut, and one
    // object spanning the whole level - a background, which nearly every level has - holds that
    // running maximum at the level's end forever, so every query degenerates into a scan of the
    // entire prefix. The segment tree costs one extra array and cannot degenerate that way.
    //
    // TWO WRITE MODES, WHICH IS THE WHOLE POINT. Add APPENDS and marks the array unsorted, so
    // loading a level is n appends and one sort rather than n insertions; Update and Remove work in
    // place and keep everything valid, so an edit pays neither. Query builds first if anything is
    // pending, exactly as the tree did, so forgetting to call Build is slow rather than wrong.
    //
    // ORDER OF RESULTS IS NOT PART OF THE CONTRACT, the same promise the tree made. Whoever needs
    // one imposes it - see Services.GameEditor's FrameHierarchyOrder, which already has to.
    //
    // NOTHING DERIVED LIVES IN A PLAIN FIELD, and that is a correctness requirement rather than
    // tidiness: this struct is COPIED into a job (LevelFrameStateBuilder captures it, BuildIdsJob
    // queries the copy), and a copy shares the native containers while every ordinary field in it
    // goes stale the moment the original is rebuilt. A cached leaf offset read by a stale copy makes
    // the query treat internal nodes as leaves - it reports objects on frames they never occupied
    // and reports some of them twice, which is exactly what the frame-build tests caught. So the
    // leaf offset is DERIVED from the shared array's own length, and the sorted flag lives in a
    // NativeReference, which is shared like everything else here.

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

        // Implicit segment tree over Entries, laid out as a perfect binary tree: Maxima[1] is the
        // root, Maxima[LeafBase + i] is Entries[i].To, and a node's value is the maximum of its two
        // children. Padded to a power of two so a child is 2*node and 2*node+1 with no arithmetic
        // per level; the padding leaves hold int.MinValue and therefore prune immediately.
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

        // IN PLACE, and this is the operation the whole type exists for: an editor drag calls it
        // once per dragged frame. It removes and re-inserts at the sorted position rather than
        // marking the array dirty, so nothing is sorted and nothing is partitioned - what it costs
        // is two memmoves and one linear pass over the maxima.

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

            // ONLY WHAT MOVED, and this is what makes a drag affordable rather than merely cheaper
            // than the tree was. The entry left one position and arrived at another, so every leaf
            // outside the span between them holds exactly what it held before - and a one-frame drag
            // moves an entry past a handful of neighbours, not past the array. Refreshing everything
            // instead measured 3.3 ms per edit at 20 000 entries, which is most of a frame for a
            // gesture that produces one of these per frame.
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

        // The patch, for when the shape did NOT change: rewrite the leaves in [firstIndex, lastIndex]
        // and then every ancestor of them, level by level, which is a handful of nodes rather than
        // the array. Falls back to the full pass when the leaf count moved, since then the ancestors
        // of a leaf are not the nodes they were.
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
