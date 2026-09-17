using BH.Services.Shared.UI;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // The wiring half of TabStripArrows needs a laid-out panel and is unreachable from EditMode; the
    // DECISION half is pure and is the part that was wrong on screen, so it is pinned here - the same
    // split TabStripFit/TabHeaderScroll already keeps in the editor.
    [TestFixture]
    public class TabStripArrowsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsArrows_OnAStripThatFits_IsFalse()
        {
            Assert.IsFalse(TabStripArrows.NeedsArrows(600f, 900f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsArrows_OnAStripThatOverflows_IsTrue()
        {
            Assert.IsTrue(TabStripArrows.NeedsArrows(1200f, 900f));
        }

        // A strip measured at exactly its frame is the everyday case, not an edge one: the header
        // container is stretched to the frame, so the two agree to the last float bit whenever
        // nothing sticks out.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsArrows_OnAStripTheExactWidthOfItsFrame_IsFalse()
        {
            Assert.IsFalse(TabStripArrows.NeedsArrows(900f, 900f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsArrows_OnAnOverflowBelowTheThreshold_IsFalse()
        {
            Assert.IsFalse(TabStripArrows.NeedsArrows(900f + TabStripArrows.Threshold, 900f));
        }

        // Nothing is decided off a frame that has not been laid out yet - which is the state the
        // Settings screen is in for every frame it spends hidden.
        [TestCase(0f, 900f)]
        [TestCase(600f, 0f)]
        [TestCase(float.NaN, 900f)]
        [TestCase(600f, float.NaN)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsArrows_WithAnUnmeasuredWidth_IsFalse(float stripWidth, float frameWidth)
        {
            Assert.IsFalse(TabStripArrows.NeedsArrows(stripWidth, frameWidth));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScrollableWidth_IsNeverNegative()
        {
            Assert.AreEqual(0f, TabStripArrows.ScrollableWidth(600f, 900f));
            Assert.AreEqual(300f, TabStripArrows.ScrollableWidth(1200f, 900f));
        }

        // An overflowing strip sitting at its start has nothing to its left, so the left arrow is
        // the one case the two arrows disagree on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsPrevious_OnAnUnscrolledStrip_IsFalse()
        {
            Assert.IsFalse(TabStripArrows.NeedsPrevious(true, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsPrevious_OnAScrolledStrip_IsTrue()
        {
            Assert.IsTrue(TabStripArrows.NeedsPrevious(true, -120f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeedsPrevious_OnAStripThatFits_IsFalse()
        {
            Assert.IsFalse(TabStripArrows.NeedsPrevious(false, -120f));
        }
    }
}
