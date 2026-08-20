using BH.Services.Shared.UI;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    [TestFixture]
    public class SafeAreaInsetsTests
    {
        private const float Tolerance = 0.001f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FullScreenSafeArea_NoMinimum_IsZero()
        {
            var screen = new Vector2(1920f, 1080f);
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 1920f, 1080f), screen, screen, 0f);

            Assert.IsTrue(insets.IsZero, insets.ToString());
        }

        // A desktop screen and a panel of a different size still resolve to nothing WHEN NO FLOOR IS
        // ASKED FOR: the cutout half of the math is mobile-only, and the base inset the service passes
        // in is what covers the desktop case.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FullScreenSafeArea_ScaledPanel_NoMinimum_IsZero()
        {
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 2532f, 1170f),
                new Vector2(2532f, 1170f), new Vector2(1920f, 887f), 0f);

            Assert.IsTrue(insets.IsZero, insets.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_PortraitCutout_FlipsY()
        {
            var screen = new Vector2(1170f, 2532f);

            // Notch at the top of the SCREEN, which is the high end of a bottom-up Y axis.
            var safeArea = Rect.MinMaxRect(0f, 102f, 1170f, 2385f);
            var insets = SafeAreaInsets.Resolve(safeArea, screen, screen, 0f);

            Assert.AreEqual(0f, insets.Left, Tolerance);
            Assert.AreEqual(0f, insets.Right, Tolerance);
            Assert.AreEqual(147f, insets.Top, Tolerance, "top must come from the far edge of a bottom-up rect");
            Assert.AreEqual(102f, insets.Bottom, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_LandscapeCutout_InsetsOnlyItsOwnEdge()
        {
            var screen = new Vector2(2532f, 1170f);
            var safeArea = Rect.MinMaxRect(132f, 63f, 2532f, 1170f);
            var insets = SafeAreaInsets.Resolve(safeArea, screen, screen, 0f);

            Assert.AreEqual(132f, insets.Left, Tolerance);
            Assert.AreEqual(0f, insets.Right, Tolerance);
            Assert.AreEqual(0f, insets.Top, Tolerance);
            Assert.AreEqual(63f, insets.Bottom, Tolerance);
        }

        // The whole point of resolving in fractions: a panel scaled by UI Toolkit gets insets scaled by
        // the same factor, with no copy of Unity's scale-mode formula anywhere in the project.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_ScaledPanel_ScalesInsetsByTheSameFactor()
        {
            var screen = new Vector2(1170f, 2532f);
            var safeArea = Rect.MinMaxRect(0f, 102f, 1170f, 2385f);

            var unscaled = SafeAreaInsets.Resolve(safeArea, screen, screen, 0f);
            var halved = SafeAreaInsets.Resolve(safeArea, screen, screen * 0.5f, 0f);

            Assert.AreEqual(unscaled.Top * 0.5f, halved.Top, Tolerance);
            Assert.AreEqual(unscaled.Bottom * 0.5f, halved.Bottom, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_DegenerateScreen_IsZero_EvenWithAMinimum()
        {
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 1920f, 1080f),
                Vector2.zero, new Vector2(1920f, 1080f), SafeAreaInsets.MinInset);

            Assert.IsTrue(insets.IsZero, insets.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_DegeneratePanel_IsZero_EvenWithAMinimum()
        {
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 100f, 1920f, 980f),
                new Vector2(1920f, 1080f), Vector2.zero, SafeAreaInsets.MinInset);

            Assert.IsTrue(insets.IsZero, insets.ToString());
        }

        // A safe area reported larger than the screen would otherwise produce a NEGATIVE inset, which
        // reaches the layout as a negative padding and is a far worse failure than ignoring it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_OversizedSafeArea_ClampsToZero()
        {
            var screen = new Vector2(1920f, 1080f);
            var insets = SafeAreaInsets.Resolve(new Rect(-50f, -50f, 2100f, 1200f), screen, screen, 0f);

            Assert.IsTrue(insets.IsZero, insets.ToString());
        }

        // The base safe zone: the PC case, where the device reports no cutout at all and the walk would
        // otherwise write four zeros forever.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_FullScreenSafeArea_Minimum_InsetsEveryEdge()
        {
            var screen = new Vector2(1920f, 1080f);
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 1920f, 1080f), screen, screen,
                SafeAreaInsets.MinInset);

            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Left, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Top, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Right, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Bottom, Tolerance);
        }

        // A FLOOR, not a term - an edge a notch already cleared must not be pushed in twice, while the
        // three edges the same phone reports nothing for still get the base inset.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Minimum_DoesNotStackOnACutout()
        {
            var screen = new Vector2(2532f, 1170f);
            var safeArea = Rect.MinMaxRect(132f, 63f, 2532f, 1170f);
            var insets = SafeAreaInsets.Resolve(safeArea, screen, screen, SafeAreaInsets.MinInset);

            Assert.AreEqual(132f, insets.Left, Tolerance, "a cutout past the floor keeps its own value");
            Assert.AreEqual(63f, insets.Bottom, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Top, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Right, Tolerance);
        }

        // Taking the smaller of the two instead would let a device reporting a 2px inset end up with
        // less clearance than a desktop monitor reporting none at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_CutoutThinnerThanMinimum_TakesTheMinimum()
        {
            var screen = new Vector2(1920f, 1080f);
            var safeArea = Rect.MinMaxRect(2f, 0f, 1920f, 1080f);
            var insets = SafeAreaInsets.Resolve(safeArea, screen, screen, SafeAreaInsets.MinInset);

            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Left, Tolerance);
        }

        // The floor is in PANEL POINTS, so on a panel small enough for two opposite edges to swallow it
        // whole it is capped rather than applied - a quarter per edge, half the panel at most.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_MinimumLargerThanThePanel_IsCapped()
        {
            var screen = new Vector2(1920f, 1080f);
            var panel = new Vector2(20f, 40f);
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 1920f, 1080f), screen, panel, 1000f);

            Assert.AreEqual(5f, insets.Left, Tolerance);
            Assert.AreEqual(5f, insets.Right, Tolerance);
            Assert.AreEqual(10f, insets.Top, Tolerance);
            Assert.AreEqual(10f, insets.Bottom, Tolerance);
        }

        // Unlike the cutout half, the floor does NOT scale with the panel: it is already stated in the
        // panel's own points, which is what makes it the same visual gap as a stylesheet's own numbers.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Minimum_IsPanelPoints_NotAFractionOfTheScreen()
        {
            var screen = new Vector2(1920f, 1080f);
            var insets = SafeAreaInsets.Resolve(new Rect(0f, 0f, 1920f, 1080f), screen, screen * 0.5f,
                SafeAreaInsets.MinInset);

            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Left, Tolerance);
            Assert.AreEqual(SafeAreaInsets.MinInset, insets.Top, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Normalize_DegenerateScreen_IsWholeScreen()
        {
            var normalized = SafeAreaInsets.Normalize(new Rect(0f, 100f, 1920f, 980f), Vector2.zero);

            Assert.AreEqual(new Rect(0f, 0f, 1f, 1f), normalized);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Normalize_StaysBottomUp()
        {
            var normalized = SafeAreaInsets.Normalize(
                Rect.MinMaxRect(0f, 102f, 1170f, 2385f), new Vector2(1170f, 2532f));

            Assert.AreEqual(102f / 2532f, normalized.yMin, Tolerance);
            Assert.AreEqual(2385f / 2532f, normalized.yMax, Tolerance);
        }
    }
}
