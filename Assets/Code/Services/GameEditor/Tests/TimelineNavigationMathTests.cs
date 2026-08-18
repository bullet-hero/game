using System.Collections.Generic;
using BH.Services.GameEditor.Timelines.Utils;
using BH.Shared.Collections;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineNavigationMath. The two properties that matter: an arrow only ever reaches what is
    /// inside its own 90 degree cone (the circle cut by its diagonals), and the answer is measured
    /// in pixels rather than in frames and lanes - so it does not change with zoom, and it does
    /// change when a timeline's lane height does.
    /// </summary>
    [TestFixture]
    public class TimelineNavigationMathTests
    {
        private const float PixelsPerFrame = 20f;
        private const float LaneHeight = 20f; // square cells, so the diagonals sit at exactly 45 degrees

        private static TimelineItem Point(int id, float frame, int lane) => new(id, frame, 1f, lane);

        private static List<TimelineItem> Items(params TimelineItem[] items) => new(items);

        private static bool Find(IReadOnlyList<TimelineItem> candidates, TimelineItem origin,
            TimelineDirection direction, out int id, float laneHeight = LaneHeight)
        {
            var found = TimelineNavigationMath.TryFindTarget(candidates, Items(origin), direction,
                PixelsPerFrame, laneHeight, out var target);
            id = found ? target.Id : 0;
            return found;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Up_TakesTheNearestItemAbove()
        {
            var origin = Point(1, 10, 5);
            var candidates = Items(origin, Point(2, 10, 4), Point(3, 10, 2), Point(4, 10, 6));

            Assert.IsTrue(Find(candidates, origin, TimelineDirection.Up, out var id));
            Assert.AreEqual(2, id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Down_TakesTheNearestItemBelow()
        {
            var origin = Point(1, 10, 5);
            var candidates = Items(origin, Point(2, 10, 4), Point(3, 10, 6), Point(4, 10, 9));

            Assert.IsTrue(Find(candidates, origin, TimelineDirection.Down, out var id));
            Assert.AreEqual(3, id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void LeftRight_WalkTheOwnLane()
        {
            var origin = Point(1, 10, 5);
            var candidates = Items(origin, Point(2, 6, 5), Point(3, 14, 5), Point(4, 30, 5));

            Assert.IsTrue(Find(candidates, origin, TimelineDirection.Left, out var left));
            Assert.AreEqual(2, left);
            Assert.IsTrue(Find(candidates, origin, TimelineDirection.Right, out var right));
            Assert.AreEqual(3, right);
        }

        // The whole point of the cone: an item one lane up but very far along is NOT "up" from here,
        // it is to the side, and pressing up must not jump the timeline across to it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cone_ExcludesWhatIsMostlySideways()
        {
            var origin = Point(1, 10, 5);
            var far = Point(2, 40, 4); // 30 frames across, one lane up - outside the up cone

            Assert.IsFalse(Find(Items(origin, far), origin, TimelineDirection.Up, out _));
            Assert.IsTrue(Find(Items(origin, far), origin, TimelineDirection.Right, out var right));
            Assert.AreEqual(2, right);
        }

        // A diagonal is shared by the two cones it separates, so the item on it answers to both
        // presses - the one tie-break that leaves nothing unreachable.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ExactDiagonal_BelongsToBothNeighbouringCones()
        {
            var origin = Point(1, 10, 5);
            var diagonal = Point(2, 13, 2); // +3 frames, -3 lanes: exactly 45 degrees at square cells

            Assert.IsTrue(Find(Items(origin, diagonal), origin, TimelineDirection.Up, out var up));
            Assert.AreEqual(2, up);
            Assert.IsTrue(Find(Items(origin, diagonal), origin, TimelineDirection.Right, out var right));
            Assert.AreEqual(2, right);
        }

        // Same layout in frames and lanes, different lane height: what counts as "above" follows the
        // pixels the author actually sees, which is why the metric is pixels and not cells.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void LaneHeight_ChangesWhichConeAnItemFallsIn()
        {
            var origin = Point(1, 10, 5);
            var candidate = Point(2, 13, 4); // +3 frames, -1 lane

            Assert.IsFalse(Find(Items(origin, candidate), origin, TimelineDirection.Up, out _));

            // Four times taller lanes: the same -1 lane is now 80px up against 60px across.
            Assert.IsTrue(Find(Items(origin, candidate), origin, TimelineDirection.Up, out var id, laneHeight: 80f));
            Assert.AreEqual(2, id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EmptyCone_FindsNothing()
        {
            var origin = Point(1, 10, 0);
            Assert.IsFalse(Find(Items(origin, Point(2, 10, 3)), origin, TimelineDirection.Up, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoSelection_FindsNothing()
        {
            var candidates = Items(Point(1, 10, 5), Point(2, 10, 4));
            Assert.IsFalse(TimelineNavigationMath.TryFindTarget(candidates, new List<TimelineItem>(),
                TimelineDirection.Up, PixelsPerFrame, LaneHeight, out _));
        }

        // A clip is measured by its CENTRE, not by its start: a long clip starting far to the left
        // can still sit to the right of a short one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clips_AreComparedByTheirCenters()
        {
            var origin = new TimelineItem(1, 100f, 10f, 5); // centre at frame 105
            var wide = new TimelineItem(2, 90f, 60f, 5); // starts BEFORE the origin, centre at 120

            Assert.IsTrue(Find(Items(origin, wide), origin, TimelineDirection.Right, out var id));
            Assert.AreEqual(2, id);
        }

        // Multi-selection navigates from its leading edge, so a press keeps going the way it points
        // instead of stepping back into the block the author can already see.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void MultiSelection_StepsFromTheLeadingItem()
        {
            var first = Point(1, 10, 5);
            var second = Point(2, 20, 5);
            var candidates = Items(first, second, Point(3, 30, 5));

            Assert.IsTrue(TimelineNavigationMath.TryFindTarget(candidates, Items(first, second),
                TimelineDirection.Right, PixelsPerFrame, LaneHeight, out var right));
            Assert.AreEqual(3, right.Id);

            // ...and the other way round from the same selection.
            Assert.IsFalse(TimelineNavigationMath.TryFindTarget(candidates, Items(first, second),
                TimelineDirection.Left, PixelsPerFrame, LaneHeight, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SelectedItems_AreNeverTargets()
        {
            var origin = Point(1, 10, 5);
            var alsoSelected = Point(2, 14, 5);
            var candidates = Items(origin, alsoSelected, Point(3, 18, 5));

            // Right from the leading item (frame 14) skips the selection entirely.
            Assert.IsTrue(TimelineNavigationMath.TryFindTarget(candidates, Items(origin, alsoSelected),
                TimelineDirection.Right, PixelsPerFrame, LaneHeight, out var target));
            Assert.AreEqual(3, target.Id);
        }

        // Two items can genuinely share a centre (stacked lanes are impossible, but two clips on one
        // lane at one frame are not) - the answer must not depend on iteration order.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TiedCandidates_ResolveToTheSameItemEitherWay()
        {
            var origin = Point(1, 10, 5);
            var a = Point(7, 20, 5);
            var b = Point(3, 20, 5);

            Assert.IsTrue(Find(Items(origin, a, b), origin, TimelineDirection.Right, out var first));
            Assert.IsTrue(Find(Items(origin, b, a), origin, TimelineDirection.Right, out var second));
            Assert.AreEqual(3, first);
            Assert.AreEqual(first, second);
        }
    }
}
