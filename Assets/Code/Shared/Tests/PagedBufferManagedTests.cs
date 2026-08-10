using System;
using BH.Shared.Collections;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    /// <summary>
    /// PagedBufferManaged's contract, the load-bearing half of which is that growth never moves a
    /// page - every consumer of this type retains raw addresses across a resize.
    /// </summary>
    public class PagedBufferManagedTests
    {
        private const int SlotLength = 8;
        private const int SlotsPerPage = 4;

        // ==================== Construction ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_SlotsPerPageNotPowerOfTwo_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PagedBufferManaged<char>(SlotLength, 3));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_SlotLengthNotPositive_Throws()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new PagedBufferManaged<char>(0, SlotsPerPage));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_NoInitialSlots_AllocatesNoPages()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage);

            Assert.AreEqual(0, buffer.PageCount);
            Assert.AreEqual(0, buffer.SlotCapacity);
        }

        // ==================== Capacity ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EnsureSlots_PartialPage_RoundsUpToWholePage()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage);

            buffer.EnsureSlots(SlotsPerPage + 1);

            Assert.AreEqual(2, buffer.PageCount);
            Assert.AreEqual(SlotsPerPage * 2, buffer.SlotCapacity);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EnsureSlots_AlreadyCovered_AllocatesNothing()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage);

            buffer.EnsureSlots(SlotsPerPage);

            Assert.AreEqual(1, buffer.PageCount);
        }

        // ==================== Addressing ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public unsafe void View_GetSlot_MatchesManagedPageAndOffset()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage * 3);
            var view = buffer.View;

            for (var slotIndex = 0; slotIndex < buffer.SlotCapacity; slotIndex++)
            {
                var page = buffer.GetPage(slotIndex);
                var offset = buffer.GetOffsetInPage(slotIndex);

                page[offset] = (char)('a' + slotIndex);

                Assert.AreEqual(page[offset], *view.GetSlot(slotIndex),
                    $"Pointer and managed path disagree on slot {slotIndex}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public unsafe void GetSlot_NeighbouringSlots_DoNotOverlap()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage * 2);
            var view = buffer.View;

            for (var slotIndex = 0; slotIndex < buffer.SlotCapacity; slotIndex++)
            {
                var slot = view.GetSlot(slotIndex);
                for (var i = 0; i < SlotLength; i++)
                    slot[i] = (char)('A' + slotIndex);
            }

            for (var slotIndex = 0; slotIndex < buffer.SlotCapacity; slotIndex++)
            {
                var slot = view.GetSlot(slotIndex);
                for (var i = 0; i < SlotLength; i++)
                    Assert.AreEqual((char)('A' + slotIndex), slot[i],
                        $"Slot {slotIndex} was overwritten at element {i}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetOffsetInPage_FirstSlotOfEveryPage_IsZero()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage * 3);

            for (var page = 0; page < buffer.PageCount; page++)
                Assert.AreEqual(0, buffer.GetOffsetInPage(page * SlotsPerPage));
        }

        // ==================== Growth (the invariant everything else rests on) ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public unsafe void EnsureSlots_Growth_LeavesExistingPageAddressUnchanged()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage);
            var before = buffer.View.GetSlot(0);

            buffer.EnsureSlots(SlotsPerPage * 8);

            Assert.IsTrue(before == buffer.View.GetSlot(0),
                "Growth moved an existing page - every retained pointer would dangle");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public unsafe void EnsureSlots_Growth_PreservesContentWrittenBefore()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage);

            var written = buffer.View;
            for (var slotIndex = 0; slotIndex < SlotsPerPage; slotIndex++)
                *written.GetSlot(slotIndex) = (char)('x' + slotIndex);

            buffer.EnsureSlots(SlotsPerPage * 4);

            var grown = buffer.View;
            for (var slotIndex = 0; slotIndex < SlotsPerPage; slotIndex++)
                Assert.AreEqual((char)('x' + slotIndex), *grown.GetSlot(slotIndex));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void EnsureSlots_RepeatedGrowth_KeepsManagedPagesReferenceEqual()
        {
            using var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage);
            var firstPage = buffer.GetPage(0);

            for (var step = 2; step <= 16; step *= 2)
                buffer.EnsureSlots(SlotsPerPage * step);

            Assert.AreSame(firstPage, buffer.GetPage(0));
        }

        // ==================== Disposal ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dispose_CalledTwice_DoesNotThrow()
        {
            var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage);

            buffer.Dispose();
            Assert.DoesNotThrow(() => buffer.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Dispose_AfterGrowth_ReleasesEveryPage()
        {
            var buffer = new PagedBufferManaged<char>(SlotLength, SlotsPerPage, SlotsPerPage * 4);

            Assert.DoesNotThrow(() => buffer.Dispose());
            Assert.AreEqual(0, buffer.PageCount);
        }
    }
}
