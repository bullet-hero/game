using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class PanelLayoutMathTests
    {
        private const float Tolerance = 1e-3f;

        /// <summary> What the left panel ends up covering of the whole screen, not of top-panel. </summary>
        private static float GlobalLeftWidth(PanelLayout layout) => layout.LeftWidth * layout.MainWidth / 100f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_AllClosed_LeavesEverythingToThePreview()
        {
            var layout = PanelLayoutMath.Resolve(0f, 0f, 0f);

            Assert.AreEqual(100f, layout.MainWidth, Tolerance);
            Assert.AreEqual(100f, layout.TopHeight, Tolerance);
            Assert.AreEqual(0f, layout.LeftWidth, Tolerance);
            Assert.AreEqual(100f, layout.ContainerWidth, Tolerance);
            Assert.AreEqual(0f, layout.RightWidth, Tolerance);
            Assert.AreEqual(0f, layout.BottomHeight, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_BottomIsSqueezedOnlyByRight()
        {
            // The whole point of the nesting: bottom-panel spans main-panel, so opening the left
            // panel must not narrow it - only the right panel may.
            Assert.AreEqual(75f, PanelLayoutMath.Resolve(25f, 25f, 50f).MainWidth, Tolerance);
            Assert.AreEqual(75f, PanelLayoutMath.Resolve(0f, 25f, 50f).MainWidth, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LeftIsSqueezedByBottom()
        {
            var layout = PanelLayoutMath.Resolve(25f, 25f, 50f);

            Assert.AreEqual(50f, layout.TopHeight, Tolerance);
            Assert.AreEqual(50f, layout.BottomHeight, Tolerance);
        }

        [TestCase(25f, 0f)]
        [TestCase(25f, 25f)]
        [TestCase(25f, 40f)]
        [TestCase(10f, 60f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LeftKeepsItsShareOfTheWholeScreen(float leftPercent, float rightPercent)
        {
            // LeftWidthPercent is authored as a fraction of the screen, but its ratio is against
            // container-panel - the rescale is what keeps the two the same thing.
            var layout = PanelLayoutMath.Resolve(leftPercent, rightPercent, 50f);

            Assert.AreEqual(leftPercent, GlobalLeftWidth(layout), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_EveryPairSumsToOneHundred()
        {
            for (var left = 0f; left <= 100f; left += 5f)
            for (var right = 0f; right <= 100f; right += 5f)
            for (var bottom = 0f; bottom <= 100f; bottom += 25f)
            {
                var layout = PanelLayoutMath.Resolve(left, right, bottom);
                var label = $"left {left}, right {right}, bottom {bottom}";

                Assert.AreEqual(100f, layout.LeftWidth + layout.ContainerWidth, Tolerance, label);
                Assert.AreEqual(100f, layout.MainWidth + layout.RightWidth, Tolerance, label);
                Assert.AreEqual(100f, layout.TopHeight + layout.BottomHeight, Tolerance, label);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LeftNeverOverflowsWhatTheRightPanelLeftOver()
        {
            Assert.AreEqual(100f, PanelLayoutMath.Resolve(25f, 80f, 0f).LeftWidth, Tolerance);
            Assert.AreEqual(0f, PanelLayoutMath.Resolve(25f, 100f, 0f).LeftWidth, Tolerance);
            Assert.AreEqual(0f, PanelLayoutMath.Resolve(25f, 100f, 0f).MainWidth, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ClampsOutOfRangeInput()
        {
            var layout = PanelLayoutMath.Resolve(-10f, 150f, -5f);

            Assert.AreEqual(0f, layout.LeftWidth, Tolerance);
            Assert.AreEqual(100f, layout.RightWidth, Tolerance);
            Assert.AreEqual(0f, layout.BottomHeight, Tolerance);
            Assert.AreEqual(100f, layout.TopHeight, Tolerance);
        }
    }
}
