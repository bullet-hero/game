using System;
using Unity.Collections;
using UnityEngine.Assertions;

namespace BH.Shared.Collections
{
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
        }
        public void Dispose()
        {
            Items.Dispose();
            LaneToSublist.Dispose();
            Lanes.Dispose();
            IdToLane.Dispose();
        }

        /// <summary>
        /// Adds a timeline item. Id must be unique.
        /// </summary>
        public void Add(TimelineItem item)
        {
            // Безусловная проверка ДО любой мутации состояния — в отличие от UnityEngine.Assertions.Assert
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
            // вместо отдельного внешнего slice.BinarySearch(...) с 3-значным компаратором —
            // это устраняет риск расхождения tie-break/edge-case поведения между двумя
            // независимыми реализациями бинарного поиска по одному и тому же инварианту сортировки.
            var newItem = new ItemRef(item);
            var slice = Items.GetSlice(sublistIdx);
            var insertPos = BinarySearchFirstGreater(slice, item.StartX);

            // Insert using the flattened list's InsertRange (shifts elements)
            Items.InsertRange(sublistIdx, insertPos, 1);
            Items.SetElement(sublistIdx, insertPos, newItem);   // write the inserted element

            IdToLane.Add(item.Id, item.Lane);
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

            using var enumerator = Lanes.GetEnumerator();
            while (enumerator.MoveNext())
            {
                var lane = enumerator.Current;
                if (lane < yMin || lane > yMax) continue;

                var sublistIdx = LaneToSublist[lane];
                if (!Items.IsValid(sublistIdx)) continue;

                var slice = Items.GetSlice(sublistIdx);
                if (slice.Length == 0) continue;

                // Find first index with StartX > xMax
                var endIdx = BinarySearchFirstGreater(slice, xMax);
                // All elements [0, endIdx-1] have StartX <= xMax, check EndX >= xMin
                for (var j = 0; j < endIdx; j++)
                {
                    if (slice[j].EndX >= xMin)
                        results.Add(slice[j].Id);
                }
            }
        }

        // Returns the first index where StartX > val (or slice.Length if none).
        // Используется и в Query() (для отсечения по xMax), и в Add() (как точка вставки) —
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