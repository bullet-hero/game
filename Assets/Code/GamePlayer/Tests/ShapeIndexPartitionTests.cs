using BH.GamePlayer.Models;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // The shape index space is partitioned, not dense: [0, OpaqueEnd) is live, [OpaqueEnd,
    // TransparentBase) is the opaque pool's unused tail, and [TransparentBase, TransparentEnd) is
    // live again. Every one of these tests is really the same assertion - a plain [0, count) loop
    // over this space is wrong - stated once per consumer that could write one.

    public class ShapeIndexPartitionTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsLive_TheGapBetweenPools_IsNotLive()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 2, transparentBase: 10, transparentEnd: 13);

            Assert.IsTrue(space.IsLive(0));
            Assert.IsTrue(space.IsLive(1));
            Assert.IsFalse(space.IsLive(2));
            Assert.IsFalse(space.IsLive(9));
            Assert.IsTrue(space.IsLive(10));
            Assert.IsTrue(space.IsLive(12));
            Assert.IsFalse(space.IsLive(13));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LiveCount_CountsBothPools()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 2, transparentBase: 10, transparentEnd: 13);

            Assert.AreEqual(5, space.LiveCount);
        }

        // ScheduleCount is how far a job must walk, LiveCount is how many objects it will find.
        // Confusing the two is exactly how the transparent pool goes missing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScheduleCount_ReachesPastTheGap()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 2, transparentBase: 10, transparentEnd: 13);

            Assert.AreEqual(13, space.ScheduleCount);
            Assert.Greater(space.ScheduleCount, space.LiveCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OpaqueOnly_TransparentRangeIsEmpty()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 3, transparentBase: 10, transparentEnd: 10);

            Assert.AreEqual(3, space.LiveCount);
            Assert.AreEqual(10, space.ScheduleCount);
            Assert.IsTrue(space.IsLive(2));
            Assert.IsFalse(space.IsLive(10));
        }

        // The whole opaque pool empty is the ordinary case for a level with no opaque content, and
        // it is the shape a naive loop gets RIGHT by accident - which is why it must be pinned
        // alongside the one it gets wrong.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TransparentOnly_EverythingLiveSitsAfterTheBase()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 0, transparentBase: 10, transparentEnd: 14);

            Assert.AreEqual(4, space.LiveCount);
            Assert.AreEqual(14, space.ScheduleCount);
            Assert.IsFalse(space.IsLive(0));
            Assert.IsTrue(space.IsLive(10));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Empty_NothingIsLive()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 0, transparentBase: 10, transparentEnd: 10);

            Assert.AreEqual(0, space.LiveCount);
            Assert.IsFalse(space.IsLive(0));
            Assert.IsFalse(space.IsLive(10));
        }

        // No gap at all - the pools are back to back. A consumer that special-cases the gap has to
        // survive its absence.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothPoolsFull_NoGap_EveryIndexIsLive()
        {
            var space = new ShapeIndexSpace(opaqueEnd: 4, transparentBase: 4, transparentEnd: 9);

            Assert.AreEqual(9, space.LiveCount);
            Assert.AreEqual(9, space.ScheduleCount);
            for (var index = 0; index < space.ScheduleCount; index++)
                Assert.IsTrue(space.IsLive(index), $"index {index} should be live");
        }
    }
}
