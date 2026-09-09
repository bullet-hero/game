using System;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using BH.Shared.Primitives;
using Unity.Collections;
using Unity.Mathematics;

namespace BH.Shared.Collections
{
    // Placement policy used to pick which free block satisfies an Allocate() call.
    public enum AllocationFit
    {
        // First block found (in list order) that's big enough. Cheapest, most common default.
        FirstFit,
        // Smallest block that's still big enough - minimizes the leftover split off each block,
        // at the cost of scanning every free block.
        BestFit,
        // Largest available block - leaves the biggest possible leftover for future allocations,
        // at the cost of scanning every free block.
        WorstFit,
    }

    // Growable free-list allocator over one flat NativeList buffer (logic adapted from the
    // classic first-fit FreeListAllocator pattern - allocate scans free blocks for one that fits
    // per the configured AllocationFit, splitting the leftover; free coalesces with an adjacent
    // free block on either side, or both at once when it exactly fills a gap between two free
    // blocks).
    //
    // Allocate/Free only ever hand back a SegmentHandle (offset+length), never a pointer or
    // NativeSlice - specifically so growing the backing NativeList (which reallocates and moves
    // its memory) can never invalidate something a caller is holding onto. Dereference a handle
    // through GetSlice/Get/Set, which read the CURRENT backing storage fresh every call.
    [DebuggerDisplay("Allocated = {Allocated}, Capacity = {Capacity}, FreeBlocks = {FreeBlocksCount}")]
#if BH_NO_CHECKS
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.NullChecks, false)]
    [Unity.IL2CPP.CompilerServices.Il2CppSetOption(Unity.IL2CPP.CompilerServices.Option.ArrayBoundsChecks, false)]
#endif
    public struct NativeBlockAllocator<T> : IDisposable where T : unmanaged
    {
        internal struct FreeBlock
        {
            public int Offset;
            public int Length;

            public FreeBlock(int offset, int length)
            {
                Offset = offset;
                Length = length;
            }
        }

        internal NativeList<T> Data;
        internal NativeList<FreeBlock> FreeBlocks;

        public AllocationFit Fit;

        public int Capacity
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.Length;
        }
        public int Allocated { get; private set; }
        public int FreeCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Capacity - Allocated;
        }
        public int FreeBlocksCount
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => FreeBlocks.Length;
        }
        public bool IsCreated
        {
            [MethodImpl(MethodImplOptions.AggressiveInlining)]
            get => Data.IsCreated;
        }

        public NativeBlockAllocator(int initialCapacity, AllocatorManager.AllocatorHandle allocator,
            AllocationFit fit = AllocationFit.FirstFit)
        {
            AssertNonNegativeCapacity(initialCapacity);

            Data = new NativeList<T>(initialCapacity, allocator);
            FreeBlocks = new NativeList<FreeBlock>(math.max(4, initialCapacity / 4), allocator);
            Allocated = 0;
            Fit = fit;

            if (initialCapacity > 0)
            {
                Data.Resize(initialCapacity, NativeArrayOptions.ClearMemory);
                FreeBlocks.Add(new FreeBlock(0, initialCapacity));
            }
        }
        public void Dispose()
        {
            Data.Dispose();
            FreeBlocks.Dispose();
        }
        public void Clear()
        {
            FreeBlocks.Clear();
            Allocated = 0;

            if (Capacity > 0)
                FreeBlocks.Add(new FreeBlock(0, Capacity));
        }

        // Grows the backing storage on demand, so this always succeeds (aside from an invalid count).
        // Uses whichever AllocationFit this allocator was configured with.
        public SegmentHandle Allocate(int count) => AllocateImpl(count, Fit);

        // Direct-strategy entry points - bypass the configured Fit for this one call.
        public SegmentHandle AllocateFirstFit(int count) => AllocateImpl(count, AllocationFit.FirstFit);
        public SegmentHandle AllocateBestFit(int count) => AllocateImpl(count, AllocationFit.BestFit);
        public SegmentHandle AllocateWorstFit(int count) => AllocateImpl(count, AllocationFit.WorstFit);

        private SegmentHandle AllocateImpl(int count, AllocationFit fit)
        {
            AssertCreated();
            AssertPositiveCount(count);

            if (!TryFindFreeBlock(fit, count, out var blockIndex))
            {
                Grow(count);
                var found = TryFindFreeBlock(fit, count, out blockIndex);
                AssertCondition(found, "Grow() must always make enough room for the requested count");
            }

            var block = FreeBlocks[blockIndex];
            if (block.Length == count)
                FreeBlocks.RemoveAtSwapBack(blockIndex);
            else
                FreeBlocks[blockIndex] = new FreeBlock(block.Offset + count, block.Length - count);

            Allocated += count;
            return new SegmentHandle(block.Offset, count);
        }

        public void Free(SegmentHandle handle)
        {
            Free(handle.Offset, handle.Length);
        }
        // Coalesces with a free block ending exactly at `offset` (prev), a free block starting
        // exactly at `offset + count` (next), both at once (filling a gap between two free
        // blocks into one), or neither (plain insert).
        public void Free(int offset, int count)
        {
            AssertCreated();
            if (count <= 0) return;
            AssertRange(offset, count);
            AssertNotDoubleFree(offset, count);

            Allocated -= count;

            var mergedOffset = offset;
            var mergedLength = count;
            var prevIndex = -1;
            var nextIndex = -1;

            for (var i = 0; i < FreeBlocks.Length; i++)
            {
                var block = FreeBlocks[i];
                if (block.Offset + block.Length == mergedOffset) prevIndex = i;
                else if (mergedOffset + mergedLength == block.Offset) nextIndex = i;
            }

            if (prevIndex >= 0)
            {
                var prev = FreeBlocks[prevIndex];
                mergedOffset = prev.Offset;
                mergedLength += prev.Length;
            }
            if (nextIndex >= 0)
                mergedLength += FreeBlocks[nextIndex].Length;

            RemoveBlocks(prevIndex, nextIndex);
            FreeBlocks.Add(new FreeBlock(mergedOffset, mergedLength));
        }

        // Removes up to 2 free-block entries by index (order-independent - higher index first, so
        // removing one via swap-back can't shift the other's index out from under it).
        private void RemoveBlocks(int indexA, int indexB)
        {
            if (indexA < 0 && indexB < 0) return;
            if (indexA < 0 || indexB < 0)
            {
                FreeBlocks.RemoveAtSwapBack(math.max(indexA, indexB));
                return;
            }

            FreeBlocks.RemoveAtSwapBack(math.max(indexA, indexB));
            FreeBlocks.RemoveAtSwapBack(math.min(indexA, indexB));
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeSlice<T> GetSlice(SegmentHandle handle)
        {
            AssertCreated();
            AssertHandle(handle);
            return new NativeSlice<T>(Data.AsArray(), handle.Offset, handle.Length);
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public T Get(SegmentHandle handle, int index)
        {
            AssertCreated();
            AssertHandle(handle);
            AssertIndex(handle, index);
            return Data[handle.Offset + index];
        }
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public void Set(SegmentHandle handle, int index, T value)
        {
            AssertCreated();
            AssertHandle(handle);
            AssertIndex(handle, index);
            Data[handle.Offset + index] = value;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public NativeArray<T> AsArray()
        {
            AssertCreated();
            return Data.AsArray();
        }

        private bool TryFindFreeBlock(AllocationFit fit, int count, out int blockIndex)
        {
            switch (fit)
            {
                case AllocationFit.FirstFit: return TryFindFreeBlockFirstFit(count, out blockIndex);
                case AllocationFit.BestFit: return TryFindFreeBlockBestFit(count, out blockIndex);
                case AllocationFit.WorstFit: return TryFindFreeBlockWorstFit(count, out blockIndex);
                default: throw new ArgumentOutOfRangeException(nameof(fit), fit, null);
            }
        }

        private bool TryFindFreeBlockFirstFit(int count, out int blockIndex)
        {
            for (var i = 0; i < FreeBlocks.Length; i++)
            {
                if (FreeBlocks[i].Length >= count)
                {
                    blockIndex = i;
                    return true;
                }
            }
            blockIndex = -1;
            return false;
        }

        private bool TryFindFreeBlockBestFit(int count, out int blockIndex)
        {
            blockIndex = -1;
            var bestLength = int.MaxValue;

            for (var i = 0; i < FreeBlocks.Length; i++)
            {
                var length = FreeBlocks[i].Length;
                if (length < count || length >= bestLength) continue;

                bestLength = length;
                blockIndex = i;
            }

            return blockIndex >= 0;
        }

        private bool TryFindFreeBlockWorstFit(int count, out int blockIndex)
        {
            blockIndex = -1;
            var worstLength = -1;

            for (var i = 0; i < FreeBlocks.Length; i++)
            {
                var length = FreeBlocks[i].Length;
                if (length < count || length <= worstLength) continue;

                worstLength = length;
                blockIndex = i;
            }

            return blockIndex >= 0;
        }

        private void Grow(int atLeast)
        {
            var oldCapacity = Data.Length;
            var newCapacity = math.max(oldCapacity + atLeast, math.max(oldCapacity * 2, 4));

            Data.Resize(newCapacity, NativeArrayOptions.ClearMemory);
            FreeBlocks.Add(new FreeBlock(oldCapacity, newCapacity - oldCapacity));
        }

        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private static void AssertNonNegativeCapacity(int capacity)
        {
            if (capacity < 0)
                throw new ArgumentOutOfRangeException(nameof(capacity), "initialCapacity must be non-negative");
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertCreated()
        {
            if (!IsCreated)
                throw new InvalidOperationException("This pool is already disposed");
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertPositiveCount(int count)
        {
            if (count <= 0)
                throw new ArgumentOutOfRangeException(nameof(count), "count must be positive");
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertRange(int offset, int count)
        {
            if (offset < 0 || offset + count > Capacity)
                throw new ArgumentOutOfRangeException(nameof(offset),
                    $"Range [{offset}, {offset + count}) is out of pool bounds [0, {Capacity})");
        }
        // Catches freeing a range that (fully or partially) overlaps an ALREADY-free block -
        // typically a double free, or a stale handle that outlived a previous Free() of the same
        // range. Left undetected, it would silently corrupt Allocated and create overlapping free
        // blocks that a later Allocate could hand out twice.
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertNotDoubleFree(int offset, int count)
        {
            for (var i = 0; i < FreeBlocks.Length; i++)
            {
                var block = FreeBlocks[i];
                var overlaps = offset < block.Offset + block.Length && block.Offset < offset + count;
                if (!overlaps) continue;

                throw new InvalidOperationException(
                    $"Free({offset}, {count}) overlaps already-free block [{block.Offset}, {block.Offset + block.Length}) - possible double free");
            }
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertHandle(SegmentHandle handle)
        {
            if (!handle.IsValid || handle.Offset + handle.Length > Capacity)
                throw new ArgumentOutOfRangeException(nameof(handle), $"Invalid handle {handle} for pool of capacity {Capacity}");
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private void AssertIndex(SegmentHandle handle, int index)
        {
            if (index < 0 || index >= handle.Length)
                throw new IndexOutOfRangeException($"Index {index} is out of range [0, {handle.Length}) for handle {handle}");
        }
        [Conditional("ENABLE_UNITY_COLLECTIONS_CHECKS"), Conditional("UNITY_DOTS_DEBUG")]
        private static void AssertCondition(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }
    }
}
