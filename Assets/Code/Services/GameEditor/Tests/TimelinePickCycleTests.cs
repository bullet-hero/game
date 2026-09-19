using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelinePickCycle - the click-again-to-go-deeper walk through the items under one point on a
    /// timeline. The viewport's own walk (Models/SelectionData) is pinned by SelectionDataTests and
    /// answers the same two questions; these are the timeline's half of the same rule.
    /// </summary>
    [TestFixture]
    public class TimelinePickCycleTests
    {
        private static readonly float2 Point = new(120f, 40f);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClickingTheSamePoint_StepsOneDeeperAndWraps()
        {
            var cycle = new TimelinePickCycle();
            var candidates = new[] { 7, 8, 9 };

            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var first));
            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var second));
            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var third));
            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var fourth));

            Assert.AreEqual(7, first);
            Assert.AreEqual(8, second);
            Assert.AreEqual(9, third);
            Assert.AreEqual(7, fourth, "wraps to the front rather than running off the end");
        }

        // A click somewhere else is a NEW question, even when the same items happen to lie under
        // both points - without this, walking a stack and then clicking a neighbour hands back
        // whatever depth the walk had reached.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AMovedPoint_StartsFromTheFront()
        {
            var cycle = new TimelinePickCycle();
            var candidates = new[] { 7, 8 };

            cycle.TryResolve(Point, candidates, out _);
            Assert.IsTrue(cycle.TryResolve(new float2(Point.x + 4f, Point.y), candidates, out var id));

            Assert.AreEqual(7, id);
        }

        // Half a pixel of drift is the same pixel - a pointer resting on one point converts to the
        // same content position twice over only while nothing has scrolled.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AStillPointer_CountsAsTheSameClick()
        {
            var cycle = new TimelinePickCycle();
            var candidates = new[] { 7, 8 };

            cycle.TryResolve(Point, candidates, out _);
            Assert.IsTrue(cycle.TryResolve(new float2(Point.x + 0.2f, Point.y), candidates, out var id));

            Assert.AreEqual(8, id);
        }

        // The level plays on under a still cursor and a rebuild can renumber everything, so an index
        // into a list that has been replaced means nothing.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AChangedStack_StartsFromTheFront()
        {
            var cycle = new TimelinePickCycle();

            cycle.TryResolve(Point, new[] { 7, 8 }, out _);
            Assert.IsTrue(cycle.TryResolve(Point, new[] { 7, 9 }, out var id));

            Assert.AreEqual(7, id);
        }

        // Order is part of the identity, not only membership: the walk IS an index into it, so the
        // same items in another order would step onto a different one while reading as the same
        // stack.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AReorderedStack_StartsFromTheFront()
        {
            var cycle = new TimelinePickCycle();

            cycle.TryResolve(Point, new[] { 7, 8 }, out _);
            Assert.IsTrue(cycle.TryResolve(Point, new[] { 8, 7 }, out var id));

            Assert.AreEqual(8, id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AMiss_ForgetsTheWalk()
        {
            var cycle = new TimelinePickCycle();
            var candidates = new[] { 7, 8 };

            cycle.TryResolve(Point, candidates, out _);
            Assert.IsFalse(cycle.TryResolve(Point, System.Array.Empty<int>(), out _));
            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var id));

            Assert.AreEqual(7, id);
        }

        // A stack that SHRANK between two clicks must not be read past: the index is bounded by the
        // count the query actually produced, never by the one it was built against.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AShrunkStack_IsNeverReadPast()
        {
            var cycle = new TimelinePickCycle();

            cycle.TryResolve(Point, new[] { 7, 8, 9 }, out _);
            cycle.TryResolve(Point, new[] { 7, 8, 9 }, out _);
            cycle.TryResolve(Point, new[] { 7, 8, 9 }, out _);

            Assert.IsTrue(cycle.TryResolve(Point, new[] { 7 }, out var id));
            Assert.AreEqual(7, id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Forget_StartsTheNextClickOver()
        {
            var cycle = new TimelinePickCycle();
            var candidates = new[] { 7, 8 };

            cycle.TryResolve(Point, candidates, out _);
            cycle.Forget();

            Assert.IsTrue(cycle.TryResolve(Point, candidates, out var id));
            Assert.AreEqual(7, id);
        }
    }
}
