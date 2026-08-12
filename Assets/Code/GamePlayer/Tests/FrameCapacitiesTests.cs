using BH.GamePlayer.Models;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    public class FrameCapacitiesTests
    {
        private static FrameCapacities Of(int value) => new(value,
            value, value, value, value, value);

        // ==================== Max / Clamp ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Max_TakesTheBiggerValuePerFamily()
        {
            var a = new FrameCapacities(10, 1, 1, 30, 1, 50);
            var b = new FrameCapacities(1, 20, 20, 3, 40, 5);

            var result = FrameCapacities.Max(a, b);

            Assert.AreEqual(new FrameCapacities(10, 20, 20, 30, 40, 50), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clamp_KeepsValueInsideRange()
        {
            var result = FrameCapacities.Clamp(Of(50), Of(10), Of(100));
            Assert.AreEqual(Of(50), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clamp_RaisesBelowMinimum()
        {
            var result = FrameCapacities.Clamp(Of(1), Of(10), Of(100));
            Assert.AreEqual(Of(10), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clamp_LowersAboveMaximum()
        {
            var result = FrameCapacities.Clamp(Of(1000), Of(10), Of(100));
            Assert.AreEqual(Of(100), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Clamp_MaximumBelowMinimum_MinimumWins()
        {
            // a device whose derived ceiling somehow lands under the recommended baseline must still
            // get a usable capacity, not an inverted range
            var result = FrameCapacities.Clamp(Of(1000), Of(100), Of(10));
            Assert.AreEqual(Of(100), result);
        }

        // ==================== Scale ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scale_GrowsByFactor()
        {
            var result = FrameCapacities.Scale(Of(100), 1.5f);
            Assert.AreEqual(Of(150), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scale_RoundsUp()
        {
            var result = FrameCapacities.Scale(Of(3), 1.5f);
            Assert.AreEqual(Of(5), result); // 4.5 -> 5, never 4
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scale_FactorBelowOne_NeverShrinks()
        {
            // guards the growth path: scaling must never turn into shrinking, or the emergency
            // reallocation inside Simulate would loop forever
            var result = FrameCapacities.Scale(Of(100), 0.5f);
            Assert.AreEqual(Of(100), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scale_HugeFactor_DoesNotOverflow()
        {
            var result = FrameCapacities.Scale(Of(int.MaxValue / 2), 1000f);
            Assert.AreEqual(Of(int.MaxValue), result);
        }

        // ==================== misc ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnyGreater_TrueWhenASingleFamilyExceeds()
        {
            var a = new FrameCapacities(1, 1, 1, 1, 1, 2);
            var b = Of(1);

            Assert.IsTrue(a.AnyGreater(b));
            Assert.IsFalse(b.AnyGreater(a));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Plus_AddsPerFamily()
        {
            var result = new FrameCapacities(1, 2, 2, 3, 4, 5) + new FrameCapacities(10, 20, 20, 30, 40, 50);
            Assert.AreEqual(new FrameCapacities(11, 22, 22, 33, 44, 55), result);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GetTotalBytes_MultipliesPerFamily()
        {
            var capacities = new FrameCapacities(2, 3, 3, 4, 5, 6);
            var cost = new FrameCapacities(10, 100, 100, 1000, 10000, 100000);

            // Six terms, not five: the two shape pools are separate families and each is charged for
            // its own capacity. 20 + 300 + 300 + 4000 + 50000 + 600000
            Assert.AreEqual(654620L, capacities.GetTotalBytes(cost));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FromHint_NullHint_IsAllZeroes()
        {
            Assert.AreEqual(default(FrameCapacities), FrameCapacities.FromHint(null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FromHint_RoundTripsThroughToHint()
        {
            var source = new FrameCapacities(1, 2, 2, 3, 4, 5);
            var restored = FrameCapacities.FromHint(source.ToHint());

            Assert.AreEqual(source, restored);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void FromHint_ReadsEveryFamily()
        {
            var hint = new LevelLimitHints(1, 2, 3, 4, 5, 6);
            var capacities = FrameCapacities.FromHint(hint);

            Assert.AreEqual(1, capacities.Instances);
            Assert.AreEqual(2, capacities.ShapesOpaque);
            Assert.AreEqual(3, capacities.ShapesTransparent);
            Assert.AreEqual(4, capacities.Effects);
            Assert.AreEqual(5, capacities.Texts);
            Assert.AreEqual(6, capacities.Tracks);
        }

        // ==================== profile ====================

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Profile_NoMemory_MaximumFallsBackToRecommended()
        {
            var profile = new LevelCapacityProfile();
            var maximum = profile.GetMaximum(0);

            Assert.AreEqual(profile.Recommended, maximum);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Profile_HugeMemory_MaximumIsCappedByAbsoluteMax()
        {
            var profile = new LevelCapacityProfile();
            var maximum = profile.GetMaximum(int.MaxValue);

            Assert.AreEqual(profile.AbsoluteMax, maximum);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Profile_MaximumIsNeverBelowRecommended()
        {
            var profile = new LevelCapacityProfile();
            var maximum = profile.GetMaximum(512);

            Assert.IsFalse(profile.Recommended.AnyGreater(maximum));
        }
    }
}
