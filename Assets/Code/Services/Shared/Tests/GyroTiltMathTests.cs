using BH.SDK.Rules;
using BH.Services.Shared.Controls;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    /// <summary>
    /// GyroTiltMath: rest is lying flat against gravity, the sensitivity scales the reach, and the
    /// mapping follows the screen however the Input System rotated the reading into it.
    /// </summary>
    public class GyroTiltMathTests
    {
        private const float Tolerance = 0.0001f;

        private static readonly float DefaultSine = math.sin(math.radians(ControlsRules.DefaultTiltAngle));

        /// <summary> Gravity for a phone tilted by the given angles away from lying flat, screen up:
        /// right edge down by <paramref name="right"/> degrees, top edge down by <paramref name="top"/>. </summary>
        private static float3 Tilted(float right, float top)
        {
            var x = math.sin(math.radians(right));
            var y = math.sin(math.radians(top));
            return new float3(x, y, -math.sqrt(math.max(0f, 1f - x * x - y * y)));
        }

        private static void AssertClose(float2 expected, float2 actual)
        {
            Assert.AreEqual(expected.x, actual.x, Tolerance);
            Assert.AreEqual(expected.y, actual.y, Tolerance);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Flat_IsRest()
            => AssertClose(float2.zero, GyroTiltMath.Tilt(new float3(0f, 0f, -1f), 1f));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoReading_IsRest()
            => AssertClose(float2.zero, GyroTiltMath.Tilt(float3.zero, 1f));

        // Right edge down reads right, top edge down reads up - the way a marble would roll.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DefaultAngle_AtSensitivityOne_IsFullDeflection()
        {
            var angle = ControlsRules.DefaultTiltAngle;

            AssertClose(new float2(1f, 0f), GyroTiltMath.Tilt(Tilted(angle, 0f), 1f));
            AssertClose(new float2(-1f, 0f), GyroTiltMath.Tilt(Tilted(-angle, 0f), 1f));
            AssertClose(new float2(0f, 1f), GyroTiltMath.Tilt(Tilted(0f, angle), 1f));
            AssertClose(new float2(0f, -1f), GyroTiltMath.Tilt(Tilted(0f, -angle), 1f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void DoubleSensitivity_ReachesFullAtHalfTheSine()
        {
            var right = math.degrees(math.asin(DefaultSine * 0.5f));

            AssertClose(new float2(1f, 0f), GyroTiltMath.Tilt(Tilted(right, 0f), 2f));
            AssertClose(new float2(0.5f, 0f), GyroTiltMath.Tilt(Tilted(right, 0f), 1f));
        }

        // A reading's length is not the measurement - an accelerometer adds the hand's own motion, and
        // a sensor may report in m/s^2 rather than in g.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Magnitude_DoesNotMatter()
        {
            var unit = Tilted(8f, -5f);
            AssertClose(GyroTiltMath.Tilt(unit, 1f), GyroTiltMath.Tilt(unit * 9.81f, 1f));
        }

        // Past vertical the sine shrinks again; the answer must stay "all the way" instead of easing off.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void ScreenDown_SaturatesInTheDirectionItWentOver()
        {
            var value = GyroTiltMath.Tilt(new float3(0.3f, 0f, 0.9f), 1f);

            AssertClose(new float2(1f, 0f), value);
        }

        // The Input System hands gravity over already rotated into screen space for 0/90/180/270. So a
        // tilt that is "towards the screen's right" must read the same whichever way the phone is
        // turned: rotating the reading and the expectation together must agree.
        [TestCase(0)]
        [TestCase(1)]
        [TestCase(2)]
        [TestCase(3)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void QuarterTurns_RotateWithTheScreen(int quarters)
        {
            var reading = Tilted(6f, 3f);
            var angle = quarters * math.PI * 0.5f;
            var rotation = new float2x2(math.cos(angle), -math.sin(angle), math.sin(angle), math.cos(angle));

            var rotated = new float3(math.mul(rotation, reading.xy), reading.z);

            AssertClose(math.mul(rotation, GyroTiltMath.Tilt(reading, 1f)), GyroTiltMath.Tilt(rotated, 1f));
        }
    }
}
