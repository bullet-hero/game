using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // The half of TabHeaderScroll an EditMode test can reach at all - TabHeaderScrollTests' own
    // header records why the rest of it cannot. What is worth pinning is not the comparison but the
    // MEMORY around it: compacting changes the width being compared, so a rule that re-measured
    // after every switch would flip back and forth once per frame forever.

    public class TabStripFitTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldCompact_WhenTheCaptionsNoLongerFit()
        {
            Assert.IsTrue(TabStripFit.ShouldCompact(600f, 500f, false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldNotCompact_WhileTheyStillFit()
        {
            Assert.IsFalse(TabStripFit.ShouldCompact(600f, 600f, false));
        }

        // THE LOOP THIS EXISTS TO PREVENT: at 550 the expanded strip does not fit, so it compacts -
        // and the compacted strip fits easily, which is precisely why the answer may not be
        // recomputed from what is on screen now.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldStayCompact_AtAWidthTheExpandedStripStillDoesNotFit()
        {
            Assert.IsTrue(TabStripFit.ShouldCompact(600f, 550f, true));
        }

        // And the slack on the way back: expanding at exactly the width it needs leaves the strip
        // one pixel of a resize drag from compacting again.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldStayCompact_UntilThereIsSlackBeyondTheExpandedWidth()
        {
            Assert.IsTrue(TabStripFit.ShouldCompact(600f, 600f, true), "exactly enough is not enough");
            Assert.IsTrue(TabStripFit.ShouldCompact(600f, 600f + TabStripFit.Slack - 1f, true));
            Assert.IsFalse(TabStripFit.ShouldCompact(600f, 600f + TabStripFit.Slack, true));
        }

        // Nothing is decided off a frame that has not been laid out - a zero or a NaN is "not
        // measured yet", never "it does not fit".
        [TestCase(float.NaN, 500f)]
        [TestCase(0f, 500f)]
        [TestCase(600f, float.NaN)]
        [TestCase(600f, 0f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldCompact_WithNothingMeasured_KeepsTheAnswerItHad(float expanded, float available)
        {
            Assert.IsFalse(TabStripFit.ShouldCompact(expanded, available, false));
            Assert.IsTrue(TabStripFit.ShouldCompact(expanded, available, true));
        }

        // A measurement taken in compact mode describes the ICONS, and remembering it as the
        // expanded width is what would strand the strip without its captions forever.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AcceptsMeasurement_OnlyWhileTheCaptionsAreDrawn()
        {
            Assert.IsTrue(TabStripFit.AcceptsMeasurement(600f, false));
            Assert.IsFalse(TabStripFit.AcceptsMeasurement(300f, true));
            Assert.IsFalse(TabStripFit.AcceptsMeasurement(0f, false));
            Assert.IsFalse(TabStripFit.AcceptsMeasurement(float.NaN, false));
        }
    }
}
