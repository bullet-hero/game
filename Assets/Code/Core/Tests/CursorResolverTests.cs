using BH.Core.Utils;
using BH.SDK.Transforms;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Core.Tests
{
    /// <summary>
    /// CursorResolver: the normalized-to-world mapping in both directions, dead zone rescaling,
    /// inversion, delta accumulation and frame-rate independent smoothing.
    /// </summary>
    public class CursorResolverTests
    {
        private const float Tolerance = 0.0001f;

        /// <summary> A 20x10 camera at the origin, unrotated - so a normalized (1, 1) is (10, 5). </summary>
        private static RectTransform2D Camera() => new(float2.zero, 0f, new float2(20f, 10f));

        private static RectTransform2D MovedCamera() => new(new float2(100f, -50f), 0f, new float2(20f, 10f));

        private static void AssertClose(float2 expected, float2 actual, string message = null)
        {
            Assert.AreEqual(expected.x, actual.x, Tolerance, message);
            Assert.AreEqual(expected.y, actual.y, Tolerance, message);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Absolute_CenterIsTheCameraCenter()
            => AssertClose(float2.zero, CursorResolver.ResolveAbsolute(float2.zero, Camera()));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Absolute_CornerIsTheCameraCorner()
            => AssertClose(new float2(10f, 5f), CursorResolver.ResolveAbsolute(new float2(1f, 1f), Camera()));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Absolute_FollowsTheCameraPosition()
            => AssertClose(new float2(110f, -45f),
                CursorResolver.ResolveAbsolute(new float2(1f, 1f), MovedCamera()));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Absolute_FollowsTheCameraRotation()
        {
            var camera = new RectTransform2D(float2.zero, math.PI / 2f, new float2(20f, 10f));

            // A quarter turn takes +x to +y: the right edge of the rect is now above the camera.
            AssertClose(new float2(0f, 10f), CursorResolver.ResolveAbsolute(new float2(1f, 0f), camera));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Absolute_And_WorldToNormalized_RoundTrip()
        {
            var camera = MovedCamera();
            var normalized = new float2(0.35f, -0.8f);

            var world = CursorResolver.ResolveAbsolute(normalized, camera);
            AssertClose(normalized, CursorResolver.WorldToNormalized(world, camera));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Relative_AccumulatesFromThePreviousTarget()
        {
            var camera = Camera();
            var start = new float2(2f, 1f);

            var moved = CursorResolver.ResolveRelative(start, new float2(0.1f, 0.2f), 1f, camera);
            AssertClose(new float2(3f, 2f), moved);

            var movedAgain = CursorResolver.ResolveRelative(moved, new float2(0.1f, 0.2f), 1f, camera);
            AssertClose(new float2(4f, 3f), movedAgain);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Relative_SensitivityScalesTheDeltaNotThePosition()
        {
            var camera = Camera();
            var start = new float2(6f, 0f);

            var moved = CursorResolver.ResolveRelative(start, new float2(0.1f, 0f), 2f, camera);

            // 6 + 0.1 * 2 * 10, not 6 * 2 + anything.
            AssertClose(new float2(8f, 0f), moved);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Relative_ZeroDeltaHoldsStill()
        {
            var start = new float2(-3f, 4f);
            AssertClose(start, CursorResolver.ResolveRelative(start, float2.zero, 5f, Camera()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Carry_KeepsTheScreenPointWhenTheCameraMoves()
        {
            var target = new float2(2f, 1f);

            // (2, 1) is 0.2/0.2 inside the first camera; the moved one puts that point at (102, -49).
            AssertClose(new float2(102f, -49f), CursorResolver.CarryWithCamera(target, Camera(), MovedCamera()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Carry_FollowsRotationAndZoom()
        {
            var previous = Camera();
            var current = new RectTransform2D(new float2(5f, 5f), math.PI / 2f, new float2(40f, 20f));
            var target = new float2(10f, 0f);

            var carried = CursorResolver.CarryWithCamera(target, previous, current);

            AssertClose(CursorResolver.WorldToNormalized(target, previous),
                CursorResolver.WorldToNormalized(carried, current));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Carry_StillCameraHoldsStill()
        {
            var target = new float2(-3f, 4f);
            AssertClose(target, CursorResolver.CarryWithCamera(target, MovedCamera(), MovedCamera()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeadZone_ZeroPassesEverythingThrough()
        {
            var value = new float2(0.05f, -0.02f);
            AssertClose(value, CursorResolver.ApplyDeadZone(value, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeadZone_SwallowsSmallInput()
            => AssertClose(float2.zero, CursorResolver.ApplyDeadZone(new float2(0.1f, 0f), 0.2f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DeadZone_RescalesInsteadOfJumping()
        {
            var justPast = CursorResolver.ApplyDeadZone(new float2(0.21f, 0f), 0.2f);
            Assert.Less(math.length(justPast), 0.05f, "input just past the threshold jumped");

            var full = CursorResolver.ApplyDeadZone(new float2(1f, 0f), 0.2f);
            Assert.AreEqual(1f, math.length(full), Tolerance, "full deflection lost magnitude");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void DeadZone_KeepsDirection()
        {
            var value = new float2(0.6f, 0.8f);
            var result = CursorResolver.ApplyDeadZone(value, 0.2f);

            AssertClose(math.normalize(value), math.normalize(result));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Invert_FlipsTheRequestedAxesOnly()
        {
            var value = new float2(1f, 2f);

            AssertClose(value, CursorResolver.ApplyInvert(value, false, false));
            AssertClose(new float2(-1f, 2f), CursorResolver.ApplyInvert(value, true, false));
            AssertClose(new float2(1f, -2f), CursorResolver.ApplyInvert(value, false, true));
            AssertClose(new float2(-1f, -2f), CursorResolver.ApplyInvert(value, true, true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Smooth_ZeroSmoothingIsAPassThrough()
            => AssertClose(new float2(5f, 5f),
                CursorResolver.Smooth(float2.zero, new float2(5f, 5f), 0f, 0.016f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Smooth_MovesTowardsTheTargetWithoutOvershooting()
        {
            var result = CursorResolver.Smooth(float2.zero, new float2(10f, 0f), 0.1f, 0.016f);

            Assert.Greater(result.x, 0f);
            Assert.Less(result.x, 10f);
        }

        // Two half-steps have to land near one full step, or the same smoothing setting feels different
        // at 60 and at 240 fps - which is the whole reason the decay is exponential over deltaTime.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Smooth_IsFrameRateIndependent()
        {
            var target = new float2(10f, 0f);

            var oneStep = CursorResolver.Smooth(float2.zero, target, 0.1f, 0.032f);

            var half = CursorResolver.Smooth(float2.zero, target, 0.1f, 0.016f);
            var twoSteps = CursorResolver.Smooth(half, target, 0.1f, 0.016f);

            Assert.AreEqual(oneStep.x, twoSteps.x, 0.01f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Origin_RecenterPicksTheAvatar()
        {
            var last = new float2(3f, 3f);
            var avatar = new float2(-1f, 0f);

            AssertClose(avatar, CursorResolver.ResolveOrigin(last, avatar, true));
            AssertClose(last, CursorResolver.ResolveOrigin(last, avatar, false));
        }
    }
}