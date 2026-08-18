using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// GridMath - the viewport grid's virtualization. The properties worth pinning are the ones a
    /// wrong sign or an off-by-one would hide: the run always starts INSIDE the camera rect, panning
    /// by a whole cell keeps the count identical, and a grid too fine to read reports itself as not
    /// drawable rather than returning a truncated half of one.
    /// </summary>
    [TestFixture]
    public class GridMathTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FirstLineIndex_IsTheFirstLineAtOrAfterTheEdge()
        {
            Assert.AreEqual(3, GridMath.FirstLineIndex(2.5f, 1f));
            Assert.AreEqual(3, GridMath.FirstLineIndex(3f, 1f)); // a line exactly on the edge counts
            Assert.AreEqual(-2, GridMath.FirstLineIndex(-2.5f, 1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LineCount_CountsBothEdges()
        {
            Assert.AreEqual(11, GridMath.LineCount(0f, 10f, 1f)); // 0..10 inclusive
            Assert.AreEqual(21, GridMath.LineCount(0f, 10f, 0.5f));
            Assert.AreEqual(0, GridMath.LineCount(0.1f, 0.9f, 1f)); // no line falls inside
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DegenerateInput_CountsNothing()
        {
            Assert.AreEqual(0, GridMath.LineCount(0f, 10f, 0f));
            Assert.AreEqual(0, GridMath.LineCount(0f, 10f, -1f));
            Assert.AreEqual(0, GridMath.LineCount(10f, 0f, 1f)); // inverted range
        }

        // What the virtualization is FOR: the object count follows the screen, not the world, so
        // panning a long way changes which lines are drawn and never how many.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PanningByWholeCells_KeepsTheCountIdentical()
        {
            var half = new float2(8f, 4.5f);

            Assert.IsTrue(GridMath.TryResolve(float2.zero, half, 1f, 512, out var firstA, out var countA));
            Assert.IsTrue(GridMath.TryResolve(new float2(1000f, -50f), half, 1f, 512, out var firstB, out var countB));

            Assert.AreEqual(countA, countB);
            Assert.AreEqual(firstA + new int2(1000, -50), firstB);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolvedRun_StaysInsideTheCameraRect()
        {
            var center = new float2(3.3f, -7.1f);
            var half = new float2(5f, 2f);
            const float cell = 0.7f;

            Assert.IsTrue(GridMath.TryResolve(center, half, cell, 512, out var first, out var count));

            var min = center - half;
            var max = center + half;

            var firstX = GridMath.LinePosition(first.x, 0, cell);
            var lastX = GridMath.LinePosition(first.x, count.x - 1, cell);
            Assert.GreaterOrEqual(firstX, min.x);
            Assert.LessOrEqual(lastX, max.x);

            // ...and the lines just outside the run really are outside the rect - the run is the
            // WHOLE intersection, not merely a subset of it.
            Assert.Less(GridMath.LinePosition(first.x, -1, cell), min.x);
            Assert.Greater(GridMath.LinePosition(first.x, count.x, cell), max.x);
        }

        // Zoomed far enough out the cells are thinner than a pixel: more lines is less information
        // for more overdraw, so the grid reports itself as not drawable and the caller draws none.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TooManyLines_IsNotDrawableAtAll()
        {
            Assert.IsFalse(GridMath.TryResolveAxis(0f, 10000f, 1f, 512, out _, out _));
            Assert.IsFalse(GridMath.TryResolve(float2.zero, new float2(5000f, 5f), 1f, 512, out _, out _));

            // The same rect at a coarser cell is drawable again.
            Assert.IsTrue(GridMath.TryResolve(float2.zero, new float2(5000f, 5f), 100f, 512, out _, out _));
        }

        // One axis failing takes both down: half a grid reads as a broken grid, and the author
        // cannot tell a missing axis from one scrolled off screen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void OneAxisOverTheLimit_DropsBoth()
        {
            Assert.IsFalse(GridMath.TryResolve(float2.zero, new float2(1000f, 2f), 1f, 512,
                out var first, out var count));
            Assert.AreEqual(int2.zero, first);
            Assert.AreEqual(int2.zero, count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NegativeHalfSize_IsReadAsExtent()
        {
            Assert.IsTrue(GridMath.TryResolve(float2.zero, new float2(-4f, -3f), 1f, 512,
                out var first, out var count));
            Assert.AreEqual(new int2(-4, -3), first);
            Assert.AreEqual(new int2(9, 7), count);
        }

        // Half a cell, so an object can be parked on a crossing AND in a cell's own centre.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SnapStep_IsHalfACell()
        {
            Assert.AreEqual(0.5f, GridMath.SnapStep(1f));
            Assert.AreEqual(0.25f, GridMath.SnapStep(0.5f));
        }
    }
}
