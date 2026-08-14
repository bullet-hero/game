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
    }
}
