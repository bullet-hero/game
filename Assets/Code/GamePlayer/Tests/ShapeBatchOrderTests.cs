using System;
using BH.GamePlayer.Models;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    /// <summary>
    /// Pins the ordering <see cref="ShapeBatchOrder"/> exists to produce: shapes that share a
    /// material and a mesh must end up adjacent, because Entities Graphics can only merge a draw
    /// across adjacent entities of one chunk.
    /// </summary>
    public class ShapeBatchOrderTests
    {
        private static ShapeBatchOrder[] Sorted(params ShapeBatchOrder[] entries)
        {
            var copy = (ShapeBatchOrder[])entries.Clone();
            Array.Sort(copy);
            return copy;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sort_EqualMaterialAndMesh_EndUpAdjacent()
        {
            var sorted = Sorted(
                new ShapeBatchOrder(1, 10, 100),
                new ShapeBatchOrder(1, 20, 101),
                new ShapeBatchOrder(1, 10, 102),
                new ShapeBatchOrder(1, 20, 103));

            Assert.AreEqual(sorted[0].BatchKey, sorted[1].BatchKey, "first pair must share a batch");
            Assert.AreEqual(sorted[2].BatchKey, sorted[3].BatchKey, "second pair must share a batch");
            Assert.AreNotEqual(sorted[1].BatchKey, sorted[2].BatchKey, "the two batches must not merge");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sort_MaterialOutranksMesh()
        {
            var sorted = Sorted(
                new ShapeBatchOrder(2, 1, 100),
                new ShapeBatchOrder(1, 9, 101),
                new ShapeBatchOrder(2, 0, 102),
                new ShapeBatchOrder(1, 0, 103));

            Assert.AreEqual(103, sorted[0].FrameIndex, "material 1 / mesh 0 sorts first");
            Assert.AreEqual(101, sorted[1].FrameIndex, "material 1 / mesh 9 stays with its material");
            Assert.AreEqual(102, sorted[2].FrameIndex);
            Assert.AreEqual(100, sorted[3].FrameIndex);
        }

        // A BatchMaterialID/BatchMeshID is an opaque handle from Entities Graphics and may well have
        // the top bit set. Packing it as a signed value would let a negative mesh id bleed into the
        // material half of the key and shuffle two different materials into one another.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sort_NegativeIds_StillGroupByMaterial()
        {
            var sorted = Sorted(
                new ShapeBatchOrder(1, -1, 100),
                new ShapeBatchOrder(2, 5, 101),
                new ShapeBatchOrder(1, 5, 102));

            Assert.AreEqual(1, sorted[0].BatchKey >> 32, "material 1 keeps the low half of the order");
            Assert.AreEqual(1, sorted[1].BatchKey >> 32);
            Assert.AreEqual(2, sorted[2].BatchKey >> 32,
                "material 2 must not be reached before material 1 ends");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Key_PacksMaterialHighAndMeshLow()
        {
            var order = new ShapeBatchOrder(7, 3, 42);

            Assert.AreEqual(7, order.BatchKey >> 32, "material occupies the high half");
            Assert.AreEqual(3, order.BatchKey & 0xFFFFFFFFL, "mesh occupies the low half");
            Assert.AreEqual(42, order.FrameIndex, "the frame index is carried, not sorted on");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CompareTo_IgnoresFrameIndex()
        {
            var first = new ShapeBatchOrder(1, 1, 500);
            var second = new ShapeBatchOrder(1, 1, 0);

            Assert.AreEqual(0, first.CompareTo(second),
                "two shapes drawing the same way are interchangeable, wherever they sit in the frame");
        }
    }
}
