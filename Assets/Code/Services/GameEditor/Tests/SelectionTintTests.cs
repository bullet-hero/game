using BH.Services.GameEditor.Timelines.Utils;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.GameEditor.Tests
{
    // What is pinned here is the ONE case a plain inversion gets wrong, because it is the case that
    // looks like the rule working: a mid grey inverts to a mid grey, so the marker a reader just
    // clicked goes on looking exactly as it did. Everything else in this file is there so that
    // fixing the grey cannot quietly break the ordinary colours around it.

    public class SelectionTintTests
    {
        private const float Tolerance = 0.001f;

        [TestCase(1f, 0f, 0f, 0f, 1f, 1f)] // red -> cyan
        [TestCase(0f, 0f, 0f, 1f, 1f, 1f)] // black -> white
        [TestCase(1f, 1f, 1f, 0f, 0f, 0f)] // white -> black
        [TestCase(1f, 0.8f, 0.2f, 0f, 0.2f, 0.8f)] // a warm marker -> its complement
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_TakesAnOrdinaryColourToItsComplement(
            float r, float g, float b, float er, float eg, float eb)
        {
            var result = SelectionTint.Invert(new Color(r, g, b));

            Assert.AreEqual(er, result.r, Tolerance);
            Assert.AreEqual(eg, result.g, Tolerance);
            Assert.AreEqual(eb, result.b, Tolerance);
        }

        // The whole reason the band exists. 0.5 grey inverts to 0.5 grey, which is the defect this
        // class was written to remove reproduced inside its own answer.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_SendsMidGreyToTheEndOfTheRampInstead()
        {
            var result = SelectionTint.Invert(new Color(0.5f, 0.5f, 0.5f));

            Assert.AreEqual(1f, result.r, Tolerance);
            Assert.AreEqual(1f, result.g, Tolerance);
            Assert.AreEqual(1f, result.b, Tolerance);
        }

        // Either side of the middle goes AWAY from where it started, so the switch is visible in
        // both directions rather than only in one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_LeavesTheFlatBandInTheDirectionItCameFrom()
        {
            var justAbove = SelectionTint.Invert(new Color(0.52f, 0.52f, 0.52f));
            var justBelow = SelectionTint.Invert(new Color(0.48f, 0.48f, 0.48f));

            Assert.AreEqual(0f, justAbove.r, Tolerance, "a hair above the middle goes black");
            Assert.AreEqual(1f, justBelow.r, Tolerance, "a hair below the middle goes white");
        }

        // A colour outside the band takes the plain inversion, which is what keeps the result
        // recognizably related to the authored one.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_OutsideTheBand_IsAPlainComplement()
        {
            // Luma of a saturated blue is 0.114 - far below the band, so nothing is snapped.
            var result = SelectionTint.Invert(new Color(0f, 0f, 1f));

            Assert.AreEqual(1f, result.r, Tolerance);
            Assert.AreEqual(1f, result.g, Tolerance);
            Assert.AreEqual(0f, result.b, Tolerance);
        }

        // A TIMELINE ITEM IS OPAQUE, so what comes out of here is too - whatever alpha went in.
        // Alpha used to be carried through on the grounds that an author who made a marker faint
        // meant it to be faint; TimelineItemsDrawer.ResolveTint now strips it before this is ever
        // reached, because a half-transparent clip on a lane holding a thousand overlapping ones is
        // not a colour anyone authored and TimelineOcclusion could not be sound with it. Both
        // branches have to agree.
        [TestCase(0.5f, 0.5f, 0.5f)]
        [TestCase(1f, 0f, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_AlwaysAnswersOpaque(float r, float g, float b)
        {
            Assert.AreEqual(1f, SelectionTint.Invert(new Color(r, g, b, 0.35f)).a, Tolerance);
        }

        // Inverting twice is not required to return the original - the band deliberately breaks
        // that - but everywhere else it must, or the colour would drift on every click.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Invert_OutsideTheBand_IsItsOwnInverse()
        {
            // Opaque, since that is the only alpha an item is ever drawn with now - and the round
            // trip has to hold for the colour an item actually carries.
            var source = new Color(0.9f, 0.15f, 0.4f, 1f);

            var round = SelectionTint.Invert(SelectionTint.Invert(source));

            Assert.AreEqual(source.r, round.r, Tolerance);
            Assert.AreEqual(source.g, round.g, Tolerance);
            Assert.AreEqual(source.b, round.b, Tolerance);
            Assert.AreEqual(source.a, round.a, Tolerance);
        }
    }
}