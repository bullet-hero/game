using System;
using System.Collections.Generic;
using Unity.Collections;
using UnityEngine.Assertions;

namespace BH.Shared.Collections
{
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct TimelineItem
    {
        public int Id;
        public float StartX;
        public float Width;
        public int Lane;

        public TimelineItem(int id, float startX, float width, int lane)
        {
            Assert.IsTrue(width >= 0, "TimelineItem: Width must be >= 0.");
            Assert.IsFalse(float.IsNaN(startX) || float.IsInfinity(startX), "TimelineItem: StartX is invalid.");

            Id = id;
            StartX = startX;
            Width = width;
            Lane = lane;
        }

        public float EndX => StartX + Width;
    }

#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct TimelineViewport
    {
        public float StartX;
        public int StartY;
        public float Width;
        public int Height;

        public TimelineViewport(float startX, int startY, float width, int height)
        {
            Assert.IsTrue(width >= 0, "TimelineViewport: Width must be >= 0.");
            Assert.IsTrue(height >= 0, "TimelineViewport: Height must be >= 0.");
            Assert.IsFalse(float.IsNaN(startX) || float.IsInfinity(startX), "TimelineViewport: StartX is invalid.");

            StartX = startX;
            StartY = startY;
            Width = width;
            Height = height;
        }

        public float EndX => StartX + Width;
        public int EndY => StartY + Height;
    }

    /// <summary>
    /// High‑performance dynamic index for timeline items (height=1, Y = lane).
    /// Uses a flattened list of lists (NativeFlattenedList) to avoid nested containers.
    /// Supports fast add, remove and viewport query. All NativeCollections, Burst‑ready.
    /// </summary>
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct TimelineSegmentTree : IDisposable
    {
        // Single contiguous storage for all lanes. Each lane is a sublist inside this flattened list.
        internal NativeFlattenedList<ItemRef> Items;

        // Lane number → sublist index inside _items
        internal NativeHashMap<int, int> LaneToSublist;

        // List of currently active lanes (used for fast iteration during queries)
        internal NativeHashSet<int> Lanes;

        // Item Id → lane number (for O(1) removal lookup)
        internal NativeHashMap<int, int> IdToLane;

        // Lane number → the widest item that lane holds. It is what lets Query start its scan
        // somewhere other than index 0: nothing starting before (xMin - maxWidth) can reach xMin.
        // It is only ever RAISED - a removal leaves it alone rather than recomputing the maximum -
        // so it can over-estimate and widen a scan, never under-estimate and miss an item.
        internal NativeHashMap<int, float> LaneMaxWidth;
        
        private readonly int _initialLaneCapacity;

        public const int DefaultLanesCount = 64;
        public const int DefaultLaneCapacity = 8;

        public TimelineSegmentTree(AllocatorManager.AllocatorHandle allocator)
            : this(DefaultLanesCount, DefaultLaneCapacity, allocator) { }

        public TimelineSegmentTree(int initialLanesCount, int initialLaneCapacity, AllocatorManager.AllocatorHandle allocator)
        {
            _initialLaneCapacity = initialLaneCapacity;
            var estimatedItems = initialLanesCount * initialLaneCapacity;
            
            Items = new NativeFlattenedList<ItemRef>(initialLanesCount, initialLaneCapacity, allocator);
            LaneToSublist = new NativeHashMap<int, int>(initialLanesCount, allocator);
            Lanes = new NativeHashSet<int>(initialLanesCount, allocator);
            IdToLane = new NativeHashMap<int, int>(estimatedItems, allocator);
            LaneMaxWidth = new NativeHashMap<int, float>(initialLanesCount, allocator);
        }
        public void Dispose()
        {
            Items.Dispose();
            LaneToSublist.Dispose();
            Lanes.Dispose();
            IdToLane.Dispose();
            LaneMaxWidth.Dispose();
        }

        // Emptying without giving the memory back: a full rebuild is what the editor does after
        // every applied operation, and disposing the whole thing to allocate it again immediately
        // was pure churn - the level that follows is the same size as the one before it.

        /// <summary> Removes every item, keeping the capacity already allocated. </summary>
        public void Clear()
        {
            Items.Clear();
            LaneToSublist.Clear();
            Lanes.Clear();
            IdToLane.Clear();
            LaneMaxWidth.Clear();
        }

        // ONE SORTED INSERT PER ITEM IS QUADRATIC, and a rebuild is the one place that shows it:
        // inserting into a lane's sorted sublist shifts its tail, and outgrowing that sublist's
        // capacity shifts every lane after it as well. A level whose objects share a handful of
        // layers - an imported level's usual shape - puts the whole level into a few lanes, so the
        // shifts are over the whole level, once per object. Sorting the input instead is one
        // List.Sort, after which each lane is filled in order into a sublist allocated at exactly
        // its final size: no shift, no growth.

        /// <summary>
        /// Replaces the whole index in one pass. <paramref name="items"/> is SORTED IN PLACE
        /// (by lane, then by start) - it is expected to be the caller's own scratch list.
        /// Ids must be unique, the same contract <see cref="Add"/> carries.
        /// </summary>
        public void Build(List<TimelineItem> items)
        {
            Clear();
            if (items == null || items.Count == 0) return;

            items.Sort(CompareLaneThenStart);

            var i = 0;
            while (i < items.Count)
            {
                var lane = items[i].Lane;

                var end = i;
                while (end < items.Count && items[end].Lane == lane) end++;

                Items.AddSubList(0, end - i, NativeArrayOptions.UninitializedMemory);
                var sublistIdx = Items.SubListsCount - 1;
                LaneToSublist.Add(lane, sublistIdx);
                Lanes.Add(lane);

                var maxWidth = 0f;
                for (; i < end; i++)
                {
                    var item = items[i];
                    Items.AddNoResize(sublistIdx, new ItemRef(item));
                    IdToLane.Add(item.Id, lane); // throws on a duplicate id, exactly as Add does
                    if (item.Width > maxWidth) maxWidth = item.Width;
                }

                LaneMaxWidth[lane] = maxWidth;
            }
        }

        private static int CompareLaneThenStart(TimelineItem a, TimelineItem b)
        {
            var lane = a.Lane.CompareTo(b.Lane);
            return lane != 0 ? lane : a.StartX.CompareTo(b.StartX);
        }

        /// <summary>
        /// Adds a timeline item. Id must be unique.
        /// </summary>
        public void Add(TimelineItem item)
        {
            // Безусловная проверка ДО любой мутации состояния - в отличие от UnityEngine.Assertions.Assert
            // (который компилируется в no-op без UNITY_ASSERTIONS), это гарантирует, что при дубле Id
            // мы никогда не оставим Items/LaneToSublist/Lanes в частично изменённом состоянии.
            if (IdToLane.ContainsKey(item.Id))
                throw new ArgumentException($"Item with Id {item.Id} already exists.");

            if (!LaneToSublist.TryGetValue(item.Lane, out var sublistIdx))
            {
                // Create a new sublist for this lane
                Items.AddSubList(length: 0, capacity: _initialLaneCapacity);
                sublistIdx = Items.SubListsCount - 1;
                LaneToSublist.Add(item.Lane, sublistIdx);
                Lanes.Add(item.Lane);
            }

            // Insert into the sorted sublist (by StartX).
            // Переиспользуем тот же самый, уже проверенный в Query() алгоритм upper_bound,
            // вместо отдельного внешнего slice.BinarySearch(...) с 3-значным компаратором -
            // это устраняет риск расхождения tie-break/edge-case поведения между двумя
            // независимыми реализациями бинарного поиска по одному и тому же инварианту сортировки.
            var newItem = new ItemRef(item);
            var slice = Items.GetSlice(sublistIdx);
            var insertPos = BinarySearchFirstGreater(slice, item.StartX);

            // Insert using the flattened list's InsertRange (shifts elements)
            Items.InsertRange(sublistIdx, insertPos, 1);
            Items.SetElement(sublistIdx, insertPos, newItem);   // write the inserted element

            IdToLane.Add(item.Id, item.Lane);

            if (!LaneMaxWidth.TryGetValue(item.Lane, out var maxWidth) || item.Width > maxWidth)
                LaneMaxWidth[item.Lane] = item.Width;
        }

        /// <summary>
        /// Removes an item by its Id. Returns true if found and removed.
        /// </summary>
        public void Remove(int id)
        {
            if (!IdToLane.TryGetValue(id, out var lane))
                return;
            
            if (!LaneToSublist.TryGetValue(lane, out var sublistIdx))
                return;
            
            if (!Items.IsValid(sublistIdx))
            {
                LaneToSublist.Remove(lane);
                IdToLane.Remove(id);
                return;
            }
            
            var slice = Items.GetSlice(sublistIdx);

            // Linear search for the id (lanes typically contain few items)
            var found = false;
            for (var i = 0; i < slice.Length; i++)
            {
                if (slice[i].Id != id) continue;
                Items.RemoveAt(sublistIdx, i);
                found = true;
                break;
            }
            // Literal, not interpolated - see InstanceIdManager. Remove runs once per item of a full
            // timeline rebuild, so an interpolated message allocates a string per object per rebuild.
            Assert.IsTrue(found, "Item not found in its lane - data structure is corrupted.");
            
            IdToLane.Remove(id);

            if (Items.GetLength(sublistIdx) == 0)
            {
                Items.SetInvalid(sublistIdx);
                LaneToSublist.Remove(lane);
                Lanes.Remove(lane);
                LaneMaxWidth.Remove(lane); // an emptied lane is the one case the maximum can be reset
            }
        }

        /// <summary>
        /// Queries all items intersecting the given viewport.
        /// Results are added to the provided NativeList (cleared first).
        /// </summary>
        public void Query(TimelineViewport viewport, NativeList<int> results)
        {
            results.Clear();
            if (viewport.Height == 0) return;

            var xMin = viewport.StartX;
            var xMax = viewport.EndX;
            var yMin = viewport.StartY;
            var yMax = viewport.EndY - 1; // lanes fully inside (height=1)

            // Ask for the lanes wanted, or walk the ones that exist - whichever is the shorter
            // loop. A viewport asks for as many lanes as fit on screen (tens), while Lanes holds
            // every lane the level uses, so walking the set and discarding most of it was the
            // ordinary case rather than the exception.
            if (yMax - yMin + 1 <= Lanes.Count)
            {
                for (var lane = yMin; lane <= yMax; lane++)
                    QueryLane(lane, xMin, xMax, results);
                return;
            }

            using var enumerator = Lanes.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var lane = enumerator.Current;
                if (lane < yMin || lane > yMax) continue;

                QueryLane(lane, xMin, xMax, results);
            }
        }

        private void QueryLane(int lane, float xMin, float xMax, NativeList<int> results)
        {
            if (!LaneToSublist.TryGetValue(lane, out var sublistIdx)) return;
            if (!Items.IsValid(sublistIdx)) return;

            var slice = Items.GetSlice(sublistIdx);
            if (slice.Length == 0) return;

            // The scan used to start at index 0, i.e. it walked every item in the lane that begins
            // before the right edge of the viewport - the whole lane, once the author has scrolled
            // to the end of a long level. Nothing starting before (xMin - the widest item this lane
            // holds) can reach xMin, so that is where it starts instead. See LaneMaxWidth for why
            // over-estimating it is safe and under-estimating it is impossible.
            LaneMaxWidth.TryGetValue(lane, out var maxWidth);
            var startIdx = BinarySearchFirstAtLeast(slice, xMin - maxWidth);
            var endIdx = BinarySearchFirstGreater(slice, xMax);

            for (var j = startIdx; j < endIdx; j++)
            {
                if (slice[j].EndX >= xMin)
                    results.Add(slice[j].Id);
            }
        }

        // Returns the first index where StartX > val (or slice.Length if none).
        // Используется и в Query() (для отсечения по xMax), и в Add() (как точка вставки) -
        // единая реализация гарантирует согласованность между вставкой и поиском.
        private static int BinarySearchFirstGreater(NativeSlice<ItemRef> slice, float val)
        {
            var lo = 0;
            var hi = slice.Length;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (slice[mid].StartX <= val)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        // Returns the first index where StartX >= val (or slice.Length if none). The strict twin
        // above cannot stand in for it: an item starting EXACTLY on the lower bound still ends on
        // xMin and is therefore inside the viewport.
        private static int BinarySearchFirstAtLeast(NativeSlice<ItemRef> slice, float val)
        {
            var lo = 0;
            var hi = slice.Length;
            while (lo < hi)
            {
                var mid = (lo + hi) / 2;
                if (slice[mid].StartX < val)
                    lo = mid + 1;
                else
                    hi = mid;
            }
            return lo;
        }

        internal struct ItemRef
        {
            public int Id;
            public float StartX;
            public float EndX;

            public ItemRef(int id, float startX, float endX)
            {
                Id = id;
                StartX = startX;
                EndX = endX;
            }
            public ItemRef(TimelineItem item)
            {
                Id = item.Id;
                StartX = item.StartX;
                EndX = item.EndX;
            }
        }
    }
}