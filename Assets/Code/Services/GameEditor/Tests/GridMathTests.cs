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
    ///
    /// The decade half is pinned separately below: what the author sees has to move by exactly one
    /// decade per decade of zoom, and it has to do so without anything popping - which is a claim
    /// about the fade reaching zero BEFORE the step under it changes, not about the step alone.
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
        // ==================== Decades ====================

        // The authored cell is what the default zoom shows, at full strength: an author who set a
        // half-unit grid sees a half-unit grid until they actually zoom somewhere else.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AtTheDefaultZoom_TheFineLevelIsTheAuthoredCell()
        {
            var levels = GridMath.ResolveLevels(1f, 5f, 5f);

            Assert.IsTrue(levels.Drawable);
            Assert.AreEqual(1f, levels.FineCell, 1e-4f);
            Assert.AreEqual(10f, levels.CoarseCell, 1e-3f);
            Assert.AreEqual(1f, levels.FineOpacity, 1e-4f);
        }

        // The whole point of the file: every decade of zoom moves the cell by exactly one decade,
        // in both directions, with the authored size as the anchor.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EachDecadeOfZoom_MovesTheCellByADecade()
        {
            Assert.AreEqual(10f, GridMath.ResolveLevels(1f, 50f, 5f).FineCell, 1e-3f);
            Assert.AreEqual(100f, GridMath.ResolveLevels(1f, 500f, 5f).FineCell, 1e-2f);
            Assert.AreEqual(0.1f, GridMath.ResolveLevels(1f, 0.5f, 5f).FineCell, 1e-5f);
            Assert.AreEqual(0.01f, GridMath.ResolveLevels(1f, 0.05f, 5f).FineCell, 1e-6f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheCoarseLevel_IsAlwaysTenFineCells()
        {
            for (var size = 0.05f; size < 400f; size *= 1.7f)
            {
                var levels = GridMath.ResolveLevels(0.75f, size, 5f);
                Assert.AreEqual(levels.FineCell * 10f, levels.CoarseCell, levels.FineCell * 1e-3f);
            }
        }

        // Nothing pops at a decade boundary: the fine level is already at zero opacity by the time
        // the step under it changes, and the level that replaces it is the one that was coarse.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CrossingADecadeBoundary_ChangesNothingVisible()
        {
            var before = GridMath.ResolveLevels(1f, 49.9f, 5f);
            var after = GridMath.ResolveLevels(1f, 50.1f, 5f);

            Assert.AreEqual(0f, before.FineOpacity, 1e-4f); // faded out before the step moved
            Assert.AreEqual(before.CoarseCell, after.FineCell, 1e-3f);
            Assert.AreEqual(1f, after.FineOpacity, 1e-4f);
        }

        // Fully visible for the first third of a decade, gone before the end of it, monotonic in
        // between - the ramp is what keeps the line COUNT bounded as well as the fade smooth.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheFineLevel_FadesOutMonotonicallyWithinTheDecade()
        {
            var previous = 1f;
            for (var t = 0f; t < 0.99f; t += 0.05f)
            {
                var levels = GridMath.ResolveLevels(1f, 5f * math.pow(10f, t), 5f);
                Assert.LessOrEqual(levels.FineOpacity, previous + 1e-4f);
                Assert.AreEqual(1f, levels.FineCell, 1e-3f); // the step itself never moved
                previous = levels.FineOpacity;
            }

            Assert.AreEqual(1f, GridMath.ResolveLevels(1f, 5f * math.pow(10f, GridMath.FadeStart), 5f).FineOpacity, 1e-4f);
            Assert.AreEqual(0f, GridMath.ResolveLevels(1f, 5f * math.pow(10f, GridMath.FadeEnd), 5f).FineOpacity, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DegenerateZoom_IsNotDrawable()
        {
            Assert.IsFalse(GridMath.ResolveLevels(0f, 5f, 5f).Drawable);
            Assert.IsFalse(GridMath.ResolveLevels(1f, 0f, 5f).Drawable);
            Assert.IsFalse(GridMath.ResolveLevels(1f, 5f, 0f).Drawable);
            Assert.IsFalse(GridMath.ResolveLevels(-1f, 5f, 5f).Drawable);
        }

        // A drag lines up with the level the author can READ, which stops being the fine one halfway
        // through its fade rather than when it finally disappears.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SnapCell_FollowsWhicheverLevelReads()
        {
            var visible = GridMath.ResolveLevels(1f, 5f, 5f);
            Assert.AreEqual(visible.FineCell, visible.SnapCell, 1e-4f);

            var faded = GridMath.ResolveLevels(1f, 5f * math.pow(10f, 0.8f), 5f);
            Assert.Less(faded.FineOpacity, GridMath.SnapVisibilityThreshold);
            Assert.AreEqual(faded.CoarseCell, faded.SnapCell, 1e-3f);
        }

        // Every tenth fine line sits exactly where a coarse one does. Drawing both would blend the
        // colour twice there, so the count the caller allocates excludes them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MinorLineCount_ExcludesTheLinesACoarseOneAlreadyDraws()
        {
            Assert.AreEqual(9, GridMath.MinorLineCount(0, 10)); // 0 is coarse
            Assert.AreEqual(9, GridMath.MinorLineCount(1, 10)); // 10 is
            Assert.AreEqual(0, GridMath.MinorLineCount(3, 0));
            Assert.AreEqual(3, GridMath.MinorLineCount(1, 3)); // none of 1..3
            Assert.AreEqual(18, GridMath.MinorLineCount(-10, 21)); // -10, 0 and 10 are coarse
            Assert.AreEqual(10, GridMath.MinorLineCount(-25, 11)); // -20 alone
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsCoarseLine_ReadsNegativeIndicesTheSameWay()
        {
            Assert.IsTrue(GridMath.IsCoarseLine(0));
            Assert.IsTrue(GridMath.IsCoarseLine(-10));
            Assert.IsTrue(GridMath.IsCoarseLine(20));
            Assert.IsFalse(GridMath.IsCoarseLine(-5));
            Assert.IsFalse(GridMath.IsCoarseLine(9));
        }
    }
}
