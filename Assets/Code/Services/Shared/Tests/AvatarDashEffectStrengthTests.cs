using BH.SDK.Rules;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // A DASH LOOKS AS LONG AS IT IS, FROM A FLOOR. The two ends are the whole contract: a full dash is
    // the effect as authored, and the shortest dash there is still shows one - at the floor, never at
    // zero, or the dash would happen without anything on screen saying so.

    /// <summary> <see cref="AvatarController.GetDashEffectStrength"/>: how a dash's length scales its
    /// trail and tint. </summary>
    public class AvatarDashEffectStrengthTests
    {
        private const float Tolerance = 0.0001f;
        private const float Floor = 0.3f;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFullDash_IsFullStrength()
            => Assert.AreEqual(1f, AvatarController.GetDashEffectStrength(1f, Floor), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheShortestDash_IsTheFloor_NotZero()
            => Assert.AreEqual(Floor,
                AvatarController.GetDashEffectStrength(AvatarRules.MinDashFraction, Floor), Tolerance);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALongerDash_IsNeverWeaker()
        {
            var previous = 0f;
            for (var step = 0; step <= 20; step++)
            {
                var fraction = AvatarRules.MinDashFraction + (1f - AvatarRules.MinDashFraction) * step / 20f;
                var strength = AvatarController.GetDashEffectStrength(fraction, Floor);
                Assert.GreaterOrEqual(strength, previous - Tolerance, $"step {step}");
                previous = strength;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AHalfDash_IsHalfwayFromTheFloor()
        {
            var half = AvatarRules.MinDashFraction + (1f - AvatarRules.MinDashFraction) * 0.5f;
            Assert.AreEqual((Floor + 1f) * 0.5f, AvatarController.GetDashEffectStrength(half, Floor), Tolerance);
        }
    }
}
