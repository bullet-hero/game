using System.Collections.Generic;
using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // The arithmetic half of gamepad navigation, and the half that can be pinned exactly: plain
    // rectangles, no panel, no layout, no device. Every case here is a shape that actually appears
    // on a screen in this game, because the two failures this replaced were both shape-specific -
    // a filter ROW where Down walked sideways, and a settings COLUMN where Down found nothing and a
    // ScrollView paged instead.

    /// <summary> That a directional move lands where a player expects it to. </summary>
    public class NavigationGeometryTests
    {
        private static Rect R(float x, float y, float w, float h) => new(x, y, w, h);

        // The level browser's filter row: chips side by side, with the results below them. Pressing
        // Down on a chip has to LEAVE the row - walking to the next chip instead is precisely the
        // defect that document-order navigation introduced.
        private static readonly Rect ChipA = R(0, 0, 40, 20);
        private static readonly Rect ChipB = R(50, 0, 40, 20);
        private static readonly Rect ChipC = R(100, 0, 40, 20);
        private static readonly Rect RowBelow = R(0, 40, 200, 30);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARowOfChips_WalksSidewaysAndLeavesDownwards()
        {
            var candidates = new List<Rect> { ChipB, ChipC, RowBelow };

            Assert.AreEqual(0, NavigationGeometry.FindBest(ChipA, candidates, NavDirection.Right),
                "right of the first chip is the second, not the third");
            Assert.AreEqual(2, NavigationGeometry.FindBest(ChipA, candidates, NavDirection.Down),
                "down from a chip leaves the row");
            Assert.AreEqual(-1, NavigationGeometry.FindBest(ChipA, candidates, NavDirection.Left),
                "nothing to the left of the first chip");
            Assert.AreEqual(-1, NavigationGeometry.FindBest(ChipA, candidates, NavDirection.Up),
                "nothing above it");
        }

        // A settings row: a label, its control, and a `?` at the end. Down from any of them goes to
        // the NEXT ROW rather than sideways within this one - the cross-axis weight is what makes
        // the row below win over a neighbour that is nearer in absolute distance.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AColumnOfRows_StaysAColumn()
        {
            var control = R(200, 0, 300, 40);
            var hint = R(520, 8, 24, 24);
            var nextControl = R(200, 60, 300, 40);

            var candidates = new List<Rect> { hint, nextControl };

            Assert.AreEqual(1, NavigationGeometry.FindBest(control, candidates, NavDirection.Down),
                "down goes to the next row, not to the `?` beside this one");
            Assert.AreEqual(0, NavigationGeometry.FindBest(control, candidates, NavDirection.Right),
                "the `?` is reached sideways");
        }

        // Overlapping on the travel axis is not "ahead": a row's own controls share a line, and
        // pressing Down must never reach one of them.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SomethingBesideTheOrigin_IsNotBelowIt()
        {
            var origin = R(0, 0, 100, 40);
            var beside = R(120, 5, 100, 30);

            Assert.IsFalse(NavigationGeometry.IsInDirection(origin, beside, NavDirection.Down));
            Assert.IsTrue(NavigationGeometry.IsInDirection(origin, beside, NavDirection.Right));
        }

        // Flush edges are the common case in a laid-out UI, and floating point makes "flush" mean
        // "within a hair of" - without the tolerance such an element counts as neither ahead nor
        // overlapping and drops out of the search entirely.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnElementFlushAgainstTheOrigin_IsStillReachable()
        {
            var origin = R(0, 0, 100, 40);
            var touching = R(0, 40, 100, 40);
            var almost = R(0, 40 - NavigationGeometry.EdgeTolerance * 0.5f, 100, 40);

            Assert.IsTrue(NavigationGeometry.IsInDirection(origin, touching, NavDirection.Down));
            Assert.IsTrue(NavigationGeometry.IsInDirection(origin, almost, NavDirection.Down),
                "a sub-pixel overlap is still below");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheNEARER_OfTwoAlignedCandidatesWins()
        {
            var origin = R(0, 0, 100, 40);
            var near = R(0, 50, 100, 40);
            var far = R(0, 200, 100, 40);

            Assert.AreEqual(0, NavigationGeometry.FindBest(origin, new List<Rect> { near, far }, NavDirection.Down));
            Assert.AreEqual(1, NavigationGeometry.FindBest(origin, new List<Rect> { far, near }, NavDirection.Down));
        }

        // The weight is what keeps a column a column. A candidate slightly nearer but well off to
        // the side must lose to one further along and lined up - otherwise a downward move drifts
        // diagonally across a settings page.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnAlignedCandidateBeatsANearerOneOffToTheSide()
        {
            var origin = R(0, 0, 100, 40);
            var alignedFurther = R(0, 100, 100, 40);
            var offsetNearer = R(400, 60, 100, 40);

            var candidates = new List<Rect> { alignedFurther, offsetNearer };

            Assert.AreEqual(0, NavigationGeometry.FindBest(origin, candidates, NavDirection.Down));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingInTheDirection_AnswersMinusOne()
        {
            var origin = R(0, 100, 100, 40);
            var above = R(0, 0, 100, 40);

            Assert.AreEqual(-1, NavigationGeometry.FindBest(origin, new List<Rect> { above }, NavDirection.Down));
            Assert.AreEqual(-1, NavigationGeometry.FindBest(origin, new List<Rect>(), NavDirection.Down));
            Assert.AreEqual(-1, NavigationGeometry.FindBest(origin, null, NavDirection.Down));
        }

        // How `NavigationScan` removes the origin from its own candidate list - by making its
        // rectangle unreachable rather than by index, since the focused element may be an inner
        // input whose index is not the one that matched.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ANaNRectangle_IsNeverChosen()
        {
            var origin = R(0, 0, 100, 40);
            var blanked = new Rect(float.NaN, float.NaN, 0f, 0f);
            var real = R(0, 50, 100, 40);

            Assert.AreEqual(1, NavigationGeometry.FindBest(origin, new List<Rect> { blanked, real }, NavDirection.Down));
            Assert.AreEqual(-1, NavigationGeometry.FindBest(origin, new List<Rect> { blanked }, NavDirection.Down));
        }

        // The level browser's card grid, which is the one place all four directions are used in
        // anger. Two rows of three.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AGridOfCards_MovesOneCellAtATimeInEveryDirection()
        {
            var cards = new List<Rect>();
            for (var row = 0; row < 2; row++)
            for (var column = 0; column < 3; column++)
                cards.Add(R(column * 110, row * 110, 100, 100));

            // The middle of the top row.
            var origin = cards[1];
            var probe = new List<Rect>(cards);
            probe[1] = new Rect(float.NaN, float.NaN, 0f, 0f);

            Assert.AreEqual(0, NavigationGeometry.FindBest(origin, probe, NavDirection.Left));
            Assert.AreEqual(2, NavigationGeometry.FindBest(origin, probe, NavDirection.Right));
            Assert.AreEqual(4, NavigationGeometry.FindBest(origin, probe, NavDirection.Down),
                "straight down, not diagonally into a corner");
            Assert.AreEqual(-1, NavigationGeometry.FindBest(origin, probe, NavDirection.Up));
        }
    }
}
