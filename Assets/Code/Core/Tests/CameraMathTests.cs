using BH.Core.Utils;
using NUnit.Framework;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Tests
{
    // The viewport-aware overloads exist because the gameplay camera does not own the whole screen:
    // GameCameraService locks camera.rect to the level's authored aspect every frame, so a pointer
    // mapped against the full screen lands off by exactly the letterbox bars. These tests pin both
    // halves of that - the new math agrees with the old one when the camera IS full-screen, and it does
    // not when the camera is letterboxed.

    /// <summary>
    /// CameraMath's viewport-aware screen mapping, and its agreement with the full-screen math.
    /// </summary>
    public class CameraMathTests
    {
        private const float Tolerance = 0.0001f;

        private static readonly float2 Resolution = new(1920f, 1080f);
        private static readonly float2 HalfSize = new(10f, 5f);

        private static readonly Rect FullScreen = new(0f, 0f, 1f, 1f);

        /// <summary> A 21:9 window showing a 16:9 level: bars top and bottom, 25% of the height each. </summary>
        private static readonly Rect Letterboxed = new(0f, 0.25f, 1f, 0.5f);

        /// <summary> A 4:3 window showing a 16:9 level: bars left and right. </summary>
        private static readonly Rect Pillarboxed = new(0.25f, 0f, 0.5f, 1f);

        private static float2 Legacy(float2 screen)
        {
            var minMult = new float2(-1f, 1f);
            var maxMult = new float2(1f, -1f);
            return BH.Shared.BHMath.Remap(screen, float2.zero, Resolution, HalfSize * minMult, HalfSize * maxMult);
        }

        private static float2 Viewport(float2 screen, Rect viewport)
            => CameraMath.ScreenToLocalViewport2D(screen, Resolution, HalfSize, viewport);

        private static void AssertClose(float2 expected, float2 actual, string message = null)
        {
            Assert.AreEqual(expected.x, actual.x, Tolerance, message);
            Assert.AreEqual(expected.y, actual.y, Tolerance, message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FullScreenViewport_AgreesWithTheLegacyMapping()
        {
            float2[] samples =
            {
                float2.zero,
                Resolution,
                Resolution * 0.5f,
                new(0f, 1080f),
                new(1920f, 0f),
                new(480f, 270f),
            };

            foreach (var sample in samples)
                AssertClose(Legacy(sample), Viewport(sample, FullScreen), $"{sample}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScreenCenter_IsCameraCenter_InEveryViewport()
        {
            var center = Resolution * 0.5f;

            AssertClose(float2.zero, Viewport(center, FullScreen), "full screen");
            AssertClose(float2.zero, Viewport(center, Letterboxed), "letterboxed");
            AssertClose(float2.zero, Viewport(center, Pillarboxed), "pillarboxed");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Letterboxed_TopOfTheImageIsTheTopEdge_NotTheTopOfTheScreen()
        {
            // The image starts a quarter of the way down the screen.
            var topOfImage = new float2(Resolution.x * 0.5f, Resolution.y * 0.25f);
            AssertClose(new float2(0f, HalfSize.y), Viewport(topOfImage, Letterboxed));

            var bottomOfImage = new float2(Resolution.x * 0.5f, Resolution.y * 0.75f);
            AssertClose(new float2(0f, -HalfSize.y), Viewport(bottomOfImage, Letterboxed));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Letterboxed_ScreenTopIsOutsideTheImage()
        {
            var result = Viewport(new float2(Resolution.x * 0.5f, 0f), Letterboxed);

            Assert.Greater(result.y, HalfSize.y, "a point on the bar mapped inside the image");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Letterboxed_DisagreesWithTheLegacyMapping()
        {
            var sample = new float2(Resolution.x * 0.5f, Resolution.y * 0.25f);

            var legacy = Legacy(sample);
            var viewport = Viewport(sample, Letterboxed);

            Assert.AreNotEqual(legacy.y, viewport.y, "the whole point of the overload is this difference");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Pillarboxed_LeftOfTheImageIsTheLeftEdge()
        {
            var leftOfImage = new float2(Resolution.x * 0.25f, Resolution.y * 0.5f);
            AssertClose(new float2(-HalfSize.x, 0f), Viewport(leftOfImage, Pillarboxed));

            var rightOfImage = new float2(Resolution.x * 0.75f, Resolution.y * 0.5f);
            AssertClose(new float2(HalfSize.x, 0f), Viewport(rightOfImage, Pillarboxed));
        }

        // CalculateContainHeight is what the editor's Ping frames an object with, so "contained" is
        // the whole assertion: whatever the target's shape, both of its axes have to end up inside
        // the camera the returned height describes.

        private static void AssertContains(float2 targetSize, float realAspect)
        {
            var height = CameraMath.CalculateContainHeight(targetSize, realAspect);
            var width = height * realAspect;

            Assert.GreaterOrEqual(height, targetSize.y - Tolerance, "height");
            Assert.GreaterOrEqual(width, targetSize.x - Tolerance, "width");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeight_ScreenShapedTarget_IsItsOwnHeight()
        {
            Assert.AreEqual(9f, CameraMath.CalculateContainHeight(new float2(16f, 9f), 16f / 9f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeight_WiderThanScreen_GrowsToFitTheWidth()
        {
            // 32 wide on a 16:9 screen needs 18 of height, not the 9 the target itself asks for.
            Assert.AreEqual(18f, CameraMath.CalculateContainHeight(new float2(32f, 9f), 16f / 9f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeight_TallerThanScreen_KeepsItsOwnHeight()
        {
            Assert.AreEqual(16f, CameraMath.CalculateContainHeight(new float2(1f, 16f), 16f / 9f), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ContainHeight_ContainsTheTarget_OnEveryShape()
        {
            foreach (var aspect in new[] { 16f / 9f, 4f / 3f, 1f, 9f / 16f })
            {
                AssertContains(new float2(1f, 1f), aspect);
                AssertContains(new float2(40f, 1f), aspect);
                AssertContains(new float2(1f, 40f), aspect);
                AssertContains(new float2(0.01f, 0.5f), aspect);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeight_ZeroAspect_FallsBackToTheHeight()
        {
            var height = CameraMath.CalculateContainHeight(new float2(4f, 3f), 0f);

            Assert.AreEqual(3f, height, Tolerance);
            Assert.IsFalse(float.IsNaN(height));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DegenerateInputs_DoNotProduceNaN()
        {
            var zeroResolution = CameraMath.ScreenToLocalViewport2D(new float2(100f, 100f), float2.zero,
                HalfSize, FullScreen);
            var zeroViewport = CameraMath.ScreenToLocalViewport2D(new float2(100f, 100f), Resolution,
                HalfSize, new Rect(0f, 0f, 0f, 0f));

            Assert.IsFalse(math.any(math.isnan(zeroResolution)));
            Assert.IsFalse(math.any(math.isnan(zeroViewport)));
        }

        // The viewport-aware framing pair below is what Ping and Ping Camera actually call: the
        // editor's camera is full-screen, but the part of it the author can see is only the hole the
        // docked panels leave. So "contained" is asserted against that SUB-RECT, and the position is
        // asserted to put the target at the sub-rect's centre rather than the screen's.

        /// <summary> The editor's left panel taking half the width. </summary>
        private static readonly Rect RightHalf = new(0.5f, 0f, 0.5f, 1f);

        /// <summary> The bottom timelines taking the lower third. </summary>
        private static readonly Rect UpperTwoThirds = new(0f, 1f / 3f, 1f, 2f / 3f);

        private static void AssertContainsViewport(float2 targetSize, float realAspect, Rect viewport)
        {
            var height = CameraMath.CalculateContainHeightViewport(targetSize, realAspect, viewport);

            Assert.GreaterOrEqual(height * viewport.height, targetSize.y - Tolerance, "height");
            Assert.GreaterOrEqual(height * realAspect * viewport.width, targetSize.x - Tolerance, "width");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeightViewport_FullScreen_AgreesWithTheFullScreenMath()
        {
            foreach (var aspect in new[] { 16f / 9f, 4f / 3f, 1f, 9f / 16f })
            {
                var target = new float2(3f, 7f);
                Assert.AreEqual(CameraMath.CalculateContainHeight(target, aspect),
                    CameraMath.CalculateContainHeightViewport(target, aspect, FullScreen), Tolerance);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeightViewport_NarrowerPanel_NeedsATallerCamera()
        {
            var target = new float2(1f, 1f);
            const float aspect = 16f / 9f;

            var full = CameraMath.CalculateContainHeightViewport(target, aspect, FullScreen);
            var half = CameraMath.CalculateContainHeightViewport(target, aspect, RightHalf);

            Assert.AreEqual(1f, full, Tolerance);
            Assert.AreEqual(1.125f, half, Tolerance);
            Assert.Greater(half, full);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ContainHeightViewport_ContainsTheTarget_InsideThePanel()
        {
            foreach (var aspect in new[] { 16f / 9f, 4f / 3f, 1f, 9f / 16f })
            foreach (var viewport in new[] { FullScreen, RightHalf, UpperTwoThirds, Letterboxed, Pillarboxed })
            {
                AssertContainsViewport(new float2(1f, 1f), aspect, viewport);
                AssertContainsViewport(new float2(40f, 1f), aspect, viewport);
                AssertContainsViewport(new float2(1f, 40f), aspect, viewport);
                AssertContainsViewport(new float2(0.01f, 0.5f), aspect, viewport);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ContainHeightViewport_DegenerateRect_FallsBackToTheWholeScreen()
        {
            var target = new float2(4f, 3f);
            const float aspect = 16f / 9f;
            var expected = CameraMath.CalculateContainHeight(target, aspect);

            Assert.AreEqual(expected,
                CameraMath.CalculateContainHeightViewport(target, aspect, new Rect(0f, 0f, 0f, 0f)), Tolerance);
            Assert.AreEqual(expected,
                CameraMath.CalculateContainHeightViewport(target, aspect, new Rect(0.2f, 0.2f, 0.5f, 0f)), Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ViewportCenterPosition_FullScreen_IsTheTargetItself()
        {
            var target = new float2(3f, -7f);

            AssertClose(target, CameraMath.CalculateViewportCenterPosition(target, HalfSize, FullScreen));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ViewportCenterPosition_PanelOnTheRight_PushesTheCameraLeft()
        {
            // The visible hole is the right half, so the camera has to sit LEFT of the target for the
            // target to land in the middle of that half.
            var camera = CameraMath.CalculateViewportCenterPosition(float2.zero, HalfSize, RightHalf);

            AssertClose(new float2(-HalfSize.x * 0.5f, 0f), camera);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ViewportCenterPosition_TimelinesAtTheBottom_PushesTheCameraDown()
        {
            // The hole's centre sits at 2/3 of the screen height, i.e. 1/6 above the middle - so the
            // camera drops by that much for the target to land there.
            var camera = CameraMath.CalculateViewportCenterPosition(float2.zero, HalfSize, UpperTwoThirds);

            AssertClose(new float2(0f, -HalfSize.y / 3f), camera);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ViewportCenterPosition_PutsTheTargetAtThePanelsCentre()
        {
            var target = new float2(12f, -4f);

            foreach (var viewport in new[] { FullScreen, RightHalf, UpperTwoThirds, Pillarboxed })
            {
                var camera = CameraMath.CalculateViewportCenterPosition(target, HalfSize, viewport);

                // Mapped back through the pointer math: the centre of the panel must resolve to the
                // very point that was framed. The camera itself spans the WHOLE screen here - the
                // panel is a window onto part of it, not a letterbox - so the mapping is the
                // full-screen one, which is exactly the distinction this pair encodes.
                var centerScreen = new float2(viewport.center.x * Resolution.x,
                    (1f - viewport.center.y) * Resolution.y);
                var local = CameraMath.ScreenToLocalViewport2D(centerScreen, Resolution, HalfSize, FullScreen);

                AssertClose(target, camera + local, viewport.ToString());
            }
        }
    }
}
