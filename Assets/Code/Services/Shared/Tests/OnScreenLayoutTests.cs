using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared.Controls;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Shared.Tests
{
    // ONE COMPUTATION, TWO READERS: the touch driver decides what a finger landed on and the view
    // draws what the finger should land on, both out of GetRect. So the invariant worth testing is
    // not any single number but that the two can never disagree - hence the Contains sweep, which is
    // the "a button you can see but cannot press" defect written as an assertion.
    //
    // The landscape rects below are HARD-CODED rather than recomputed from the formula, and that is
    // the point of them. Sizing moved from the screen's height to its short axis so the controls stop
    // ballooning in portrait; the claim that came with it is that the change costs exactly nothing
    // above 1:1, and a test that re-derived the expected value from the same code could not tell.

    public class OnScreenLayoutTests
    {
        private const float Tolerance = 1e-5f;

        private const float Size = 0.25f;

        private const float Aspect43 = 4f / 3f;
        private const float Aspect169 = 16f / 9f;
        private const float Aspect219 = 21f / 9f;
        private const float Aspect34 = 3f / 4f;
        private const float Aspect916 = 9f / 16f;
        private const float Aspect921 = 9f / 21f;

        private static readonly ScreenAnchor[] Anchors =
        {
            ScreenAnchor.BottomLeft, ScreenAnchor.BottomCenter, ScreenAnchor.BottomRight,
            ScreenAnchor.CenterLeft, ScreenAnchor.Center, ScreenAnchor.CenterRight,
            ScreenAnchor.TopLeft, ScreenAnchor.TopCenter, ScreenAnchor.TopRight,
        };

        private static readonly float[] EveryAspect =
        {
            Aspect43, Aspect169, Aspect219, Aspect34, Aspect916, Aspect921,
        };

        private static void AssertRect(Rect actual, float x, float y, float w, float h, string what)
        {
            Assert.AreEqual(x, actual.x, Tolerance, $"{what}: x");
            Assert.AreEqual(y, actual.y, Tolerance, $"{what}: y");
            Assert.AreEqual(w, actual.width, Tolerance, $"{what}: width");
            Assert.AreEqual(h, actual.height, Tolerance, $"{what}: height");
        }

        #region The landscape lock

        // Every one of these numbers is what the height-fraction formula produced before the short
        // axis replaced it. If one moves, a shipped layout moved with it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRect_LandscapeShapes_AreUnchanged()
        {
            // 16:9 - width 0.25 / (16/9) = 0.140625, margin 0.04 / (16/9) = 0.0225.
            AssertRect(GetRect(ScreenAnchor.BottomLeft, Aspect169),
                0.0225f, 0.04f, 0.140625f, 0.25f, "16:9 bottom-left");
            AssertRect(GetRect(ScreenAnchor.TopRight, Aspect169),
                0.836875f, 0.71f, 0.140625f, 0.25f, "16:9 top-right");
            AssertRect(GetRect(ScreenAnchor.Center, Aspect169),
                0.4296875f, 0.375f, 0.140625f, 0.25f, "16:9 centre");

            // 4:3 - width 0.1875, margin 0.03.
            AssertRect(GetRect(ScreenAnchor.BottomLeft, Aspect43),
                0.03f, 0.04f, 0.1875f, 0.25f, "4:3 bottom-left");
            AssertRect(GetRect(ScreenAnchor.TopRight, Aspect43),
                0.7825f, 0.71f, 0.1875f, 0.25f, "4:3 top-right");

            // 21:9 - width 0.25 / (21/9) = 0.10714286, margin 0.04 / (21/9) = 0.01714286.
            AssertRect(GetRect(ScreenAnchor.BottomLeft, Aspect219),
                0.01714286f, 0.04f, 0.10714286f, 0.25f, "21:9 bottom-left");
            AssertRect(GetRect(ScreenAnchor.TopRight, Aspect219),
                0.87571428f, 0.71f, 0.10714286f, 0.25f, "21:9 top-right");
        }

        #endregion

        #region Portrait

        // The defect the change exists for: a control is square in PIXELS, and before this it was
        // square at s * Screen.height - which is the long axis once the phone is turned.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRect_Portrait_KeepsThePhysicalSize()
        {
            const float landscapeW = 1920f, landscapeH = 1080f;
            const float portraitW = 1080f, portraitH = 1920f;

            var landscape = GetRect(ScreenAnchor.BottomLeft, landscapeW / landscapeH);
            var portrait = GetRect(ScreenAnchor.BottomLeft, portraitW / portraitH);

            Assert.AreEqual(landscape.width * landscapeW, portrait.width * portraitW, 0.5f,
                "the control changed physical width when the phone was turned");
            Assert.AreEqual(landscape.height * landscapeH, portrait.height * portraitH, 0.5f,
                "the control changed physical height when the phone was turned");

            // And it is square in pixels in both, which is what the aspect division is for.
            Assert.AreEqual(portrait.width * portraitW, portrait.height * portraitH, 0.5f);
        }

        // A large control on the tallest phone shape. Before the fix the width fraction alone came
        // out above 2, so the control ran off both sides of the screen.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetRect_Portrait_StaysOnScreen()
        {
            foreach (var anchor in Anchors)
            foreach (var aspect in EveryAspect)
            {
                var rect = OnScreenLayout.GetRect(anchor, 0.9f, Handedness.Right, aspect);

                Assert.GreaterOrEqual(rect.xMin, -Tolerance, $"{anchor} at {aspect}: xMin");
                Assert.LessOrEqual(rect.xMax, 1f + Tolerance, $"{anchor} at {aspect}: xMax");
                Assert.GreaterOrEqual(rect.yMin, -Tolerance, $"{anchor} at {aspect}: yMin");
                Assert.LessOrEqual(rect.yMax, 1f + Tolerance, $"{anchor} at {aspect}: yMax");
            }
        }

        #endregion

        #region The invariant both readers depend on

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Contains_HoldsForTheCentreOfEveryRect()
        {
            foreach (var anchor in Anchors)
            foreach (var aspect in EveryAspect)
            foreach (var handedness in new[] { Handedness.Right, Handedness.Left })
            {
                var rect = OnScreenLayout.GetRect(anchor, Size, handedness, aspect);
                var centre = OnScreenLayout.Center(rect);

                Assert.IsTrue(OnScreenLayout.Contains(rect, centre),
                    $"{anchor} at {aspect}, {handedness}: its own centre is outside it");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Mirror_IsAnInvolution()
        {
            foreach (var anchor in Anchors)
            {
                var there = OnScreenLayout.Mirror(anchor, Handedness.Left);
                var back = OnScreenLayout.Mirror(there, Handedness.Left);

                Assert.AreEqual(anchor, back, $"{anchor} did not mirror back to itself");
            }
        }

        // A zero or negative aspect is a screen that has not been measured yet, not a shape.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetRect_ADegenerateAspect_StillProducesAUsableRect()
        {
            var rect = OnScreenLayout.GetRect(ScreenAnchor.BottomLeft, Size, Handedness.Right, 0f);

            Assert.Greater(rect.width, 0f);
            Assert.Greater(rect.height, 0f);
            Assert.IsTrue(OnScreenLayout.Contains(rect, OnScreenLayout.Center(rect)));
        }

        #endregion

        private static Rect GetRect(ScreenAnchor anchor, float aspect)
            => OnScreenLayout.GetRect(anchor, Size, Handedness.Right, aspect);
    }
}
