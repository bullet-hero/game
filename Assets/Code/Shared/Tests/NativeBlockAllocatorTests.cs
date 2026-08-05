using System;
using BH.Shared.Collections;
using BH.Shared.Primitives;
using NUnit.Framework;
using Unity.Collections;

namespace BH.Shared.Tests
{
    public class NativeBlockAllocatorTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_CreatesFullyFreePool()
        {
            using var pool = new NativeBlockAllocator<int>(10, Allocator.Temp);

            Assert.AreEqual(10, pool.Capacity);
            Assert.AreEqual(0, pool.Allocated);
            Assert.AreEqual(10, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_ZeroCapacity_CreatesEmptyPool()
        {
            using var pool = new NativeBlockAllocator<int>(0, Allocator.Temp);

            Assert.AreEqual(0, pool.Capacity);
            Assert.AreEqual(0, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Allocate_FitsInPool_ReturnsHandleAndUpdatesCounters()
        {
            using var pool = new NativeBlockAllocator<int>(10, Allocator.Temp);

            var handle = pool.Allocate(4);

            Assert.AreEqual(0, handle.Offset);
            Assert.AreEqual(4, handle.Length);
            Assert.AreEqual(4, pool.Allocated);
            Assert.AreEqual(6, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount); // leftover free block after the split
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Allocate_ExactlyFillsBlock_RemovesFreeBlock()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);

            var handle = pool.Allocate(4);

            Assert.AreEqual(4, handle.Length);
            Assert.AreEqual(0, pool.FreeCount);
            Assert.AreEqual(0, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Allocate_MoreThanCapacity_GrowsPoolAndSucceeds()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);
            pool.Allocate(4); // fill it up

            var handle = pool.Allocate(3); // doesn't fit anymore - must grow

            Assert.AreEqual(3, handle.Length);
            Assert.GreaterOrEqual(pool.Capacity, 7);
            Assert.AreEqual(7, pool.Allocated);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Allocate_ZeroOrNegativeCount_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);

            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Allocate(0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SetAndGet_ValuesPersistInBackingStorage()
        {
            using var pool = new NativeBlockAllocator<int>(8, Allocator.Temp);
            var handle = pool.Allocate(3);

            pool.Set(handle, 0, 10);
            pool.Set(handle, 1, 20);
            pool.Set(handle, 2, 30);

            Assert.AreEqual(10, pool.Get(handle, 0));
            Assert.AreEqual(20, pool.Get(handle, 1));
            Assert.AreEqual(30, pool.Get(handle, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void GetSlice_ReflectsCurrentValues()
        {
            using var pool = new NativeBlockAllocator<int>(8, Allocator.Temp);
            var handle = pool.Allocate(3);
            pool.Set(handle, 0, 1);
            pool.Set(handle, 1, 2);
            pool.Set(handle, 2, 3);

            var slice = pool.GetSlice(handle);

            Assert.AreEqual(3, slice.Length);
            Assert.AreEqual(1, slice[0]);
            Assert.AreEqual(2, slice[1]);
            Assert.AreEqual(3, slice[2]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Handle_StaysValidAfterAnotherAllocationTriggersGrowth()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);
            var handleA = pool.Allocate(4);
            pool.Set(handleA, 0, 111);

            // Forces the backing NativeList to grow/reallocate - handleA is a plain
            // (offset, length) pair, so it must still resolve to the same values afterward.
            var handleB = pool.Allocate(4);
            pool.Set(handleB, 0, 222);

            Assert.AreEqual(111, pool.Get(handleA, 0));
            Assert.AreEqual(222, pool.Get(handleB, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_SingleAllocation_RestoresFullyFreePool()
        {
            using var pool = new NativeBlockAllocator<int>(10, Allocator.Temp);
            var handle = pool.Allocate(4);

            pool.Free(handle);

            Assert.AreEqual(0, pool.Allocated);
            Assert.AreEqual(10, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_MiddleBlock_CreatesSeparateFreeBlockWithoutMerging()
        {
            using var pool = new NativeBlockAllocator<int>(9, Allocator.Temp);
            pool.Allocate(3); // A: [0,3)
            var b = pool.Allocate(3); // B: [3,6)
            pool.Allocate(3); // C: [6,9)

            pool.Free(b);

            // A and C are still allocated, so B's freed range can't coalesce with anything
            Assert.AreEqual(6, pool.Allocated);
            Assert.AreEqual(3, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_AdjacentToOneFreeBlock_MergesIntoIt()
        {
            using var pool = new NativeBlockAllocator<int>(9, Allocator.Temp);
            var a = pool.Allocate(3); // A: [0,3)
            var b = pool.Allocate(3); // B: [3,6)
            pool.Allocate(3); // C: [6,9) - stays allocated, so nothing merges past it

            pool.Free(b); // isolated free block [3,6)
            pool.Free(a); // adjacent to b's free block on its right - should merge into [0,6)

            Assert.AreEqual(3, pool.Allocated);
            Assert.AreEqual(6, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);

            // the merged [0,6) block should satisfy an allocation that neither half could alone
            var merged = pool.Allocate(6);
            Assert.AreEqual(6, merged.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_FillingGapBetweenTwoFreeBlocks_MergesBothIntoOne()
        {
            using var pool = new NativeBlockAllocator<int>(9, Allocator.Temp);
            var a = pool.Allocate(3); // A: [0,3)
            var b = pool.Allocate(3); // B: [3,6)
            var c = pool.Allocate(3); // C: [6,9)

            pool.Free(a);
            pool.Free(c);
            Assert.AreEqual(2, pool.FreeBlocksCount);

            pool.Free(b); // fills the gap between A's and C's free blocks

            Assert.AreEqual(0, pool.Allocated);
            Assert.AreEqual(9, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_ThenAllocate_ReusesCoalescedSpace()
        {
            using var pool = new NativeBlockAllocator<int>(6, Allocator.Temp);
            var a = pool.Allocate(3);
            var b = pool.Allocate(3);

            pool.Free(a);
            pool.Free(b);

            var handle = pool.Allocate(6);

            Assert.AreEqual(6, handle.Length);
            Assert.AreEqual(0, pool.FreeCount);
            Assert.AreEqual(0, pool.FreeBlocksCount); // fully reused, no free blocks left
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_CalledTwiceOnSameHandle_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(6, Allocator.Temp);
            var handle = pool.Allocate(3);

            pool.Free(handle);

            Assert.Throws<InvalidOperationException>(() => pool.Free(handle));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_OverlappingAlreadyFreeRange_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(6, Allocator.Temp);
            pool.Allocate(3); // [0,3) stays allocated
            var b = pool.Allocate(3); // [3,6)
            pool.Free(b);

            // Overlaps the free block from b even though it wasn't obtained from Allocate
            Assert.Throws<InvalidOperationException>(() => pool.Free(4, 2));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Free_OutOfBoundsRange_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);

            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Free(2, 10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Get_IndexOutOfRangeForHandle_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);
            var handle = pool.Allocate(2);

            Assert.Throws<IndexOutOfRangeException>(() => pool.Get(handle, 2));
            Assert.Throws<IndexOutOfRangeException>(() => pool.Get(handle, -1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Get_InvalidHandle_Throws()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);

            Assert.Throws<ArgumentOutOfRangeException>(() => pool.Get(SegmentHandle.Invalid, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_NegativeCapacity_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new NativeBlockAllocator<int>(-1, Allocator.Temp));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void UsingDisposedPool_Throws()
        {
            var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);
            pool.Dispose();

            Assert.Throws<InvalidOperationException>(() => pool.Allocate(1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Clear_ResetsToFullyFreePool()
        {
            using var pool = new NativeBlockAllocator<int>(10, Allocator.Temp);
            pool.Allocate(4);
            pool.Allocate(3);

            pool.Clear();

            Assert.AreEqual(0, pool.Allocated);
            Assert.AreEqual(10, pool.FreeCount);
            Assert.AreEqual(1, pool.FreeBlocksCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Dispose_MarksPoolAsNotCreated()
        {
            var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);
            pool.Dispose();

            Assert.IsFalse(pool.IsCreated);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void SegmentHandle_Invalid_IsNotValid()
        {
            Assert.IsFalse(SegmentHandle.Invalid.IsValid);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Constructor_DefaultsToFirstFit()
        {
            using var pool = new NativeBlockAllocator<int>(4, Allocator.Temp);

            Assert.AreEqual(AllocationFit.FirstFit, pool.Fit);
        }

        // capacity=12, carved into A(len4)@0, B(len3)@4, C(len5)@7 - B is never freed, so it
        // stays allocated as a separator that keeps A's and C's freed ranges from coalescing.
        private static NativeBlockAllocator<int> BuildAbcLayout(AllocationFit fit = AllocationFit.FirstFit)
        {
            var pool = new NativeBlockAllocator<int>(12, Allocator.Temp, fit);
            pool.AllocateFirstFit(4); // A: [0,4)
            pool.AllocateFirstFit(3); // B: [4,7)
            pool.AllocateFirstFit(5); // C: [7,12)
            return pool;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllocateFirstFit_PicksFirstEligibleBlockEvenIfOversized()
        {
            using var pool = BuildAbcLayout();
            // free C then A - free list order is now [{7,5}, {0,4}], so the oversized C comes first
            pool.Free(7, 5);
            pool.Free(0, 4);

            var handle = pool.AllocateFirstFit(3);

            Assert.AreEqual(7, handle.Offset); // C's range, not the tighter-fitting A
            Assert.AreEqual(3, handle.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllocateBestFit_PicksSmallestEligibleBlock()
        {
            using var pool = BuildAbcLayout();
            // same free order/list as the FirstFit test above: [{7,5}, {0,4}]
            pool.Free(7, 5);
            pool.Free(0, 4);

            var handle = pool.AllocateBestFit(3);

            Assert.AreEqual(0, handle.Offset); // A's range - tightest fit, even though found second
            Assert.AreEqual(3, handle.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void AllocateWorstFit_PicksLargestEligibleBlock_NotFirstEncountered()
        {
            using var pool = BuildAbcLayout();
            // free A then C - free list order is [{0,4}, {7,5}]
            pool.Free(0, 4);
            pool.Free(7, 5);

            var handle = pool.AllocateWorstFit(3);

            Assert.AreEqual(7, handle.Offset); // C's range - the largest, even though A is found first
            Assert.AreEqual(3, handle.Length);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Allocate_UsesConfiguredFitStrategy()
        {
            using var pool = BuildAbcLayout(AllocationFit.BestFit);
            pool.Free(7, 5);
            pool.Free(0, 4);

            var handle = pool.Allocate(3); // no explicit strategy - must use the configured BestFit

            Assert.AreEqual(0, handle.Offset);
        }
    }
}
