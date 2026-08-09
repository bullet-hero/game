using BH.Core.Models.Groups;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Pins the three-tier resolution: a launch override outranks the level, the level outranks a
    // generated seed, and zero means "no opinion" at both authored tiers rather than seed number
    // zero. The last one is what keeps an ordinary level rerolling on every load.

    [TestFixture]
    public class SettingsGroupSeedTests
    {
        private const int LaunchSeed = 777;
        private const int AuthoredSeed = 12345;

        private static LevelSettings Settings(int seed)
        {
            var settings = new LevelSettings { Seed = seed };
            return settings;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_LaunchOverride_WinsOverAuthored()
        {
            var group = new SettingsGroup();
            group.Set(Settings(AuthoredSeed), LaunchSeed);

            Assert.AreEqual((uint)LaunchSeed, group.Seed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_NoOverride_UsesAuthored()
        {
            var group = new SettingsGroup();
            group.Set(Settings(AuthoredSeed), LevelRules.NullSeed);

            Assert.AreEqual((uint)AuthoredSeed, group.Seed);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Set_NeitherTierSet_GeneratesNonZeroSeed()
        {
            var group = new SettingsGroup();
            group.Set(Settings(LevelRules.NullSeed), LevelRules.NullSeed);

            Assert.AreNotEqual(0u, group.Seed);
        }

        // Not "a generated seed is random" (it is, and asserting on that is a flaky test waiting to
        // happen) but "an unpinned level does not silently become pinned": two loads of the same
        // level must be free to differ, which is exactly what makes writing a seed down meaningful.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Set_NeitherTierSet_DoesNotPinToOneValue()
        {
            var settings = Settings(LevelRules.NullSeed);
            var seen = new System.Collections.Generic.HashSet<uint>();

            for (var i = 0; i < 32; i++)
            {
                var group = new SettingsGroup();
                group.Set(settings, LevelRules.NullSeed);
                seen.Add(group.Seed);
            }

            Assert.Greater(seen.Count, 1);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveSeed_MatchesSetBehaviour()
        {
            Assert.AreEqual((uint)LaunchSeed, SettingsGroup.ResolveSeed(LaunchSeed, AuthoredSeed));
            Assert.AreEqual((uint)AuthoredSeed, SettingsGroup.ResolveSeed(LevelRules.NullSeed, AuthoredSeed));
            Assert.AreNotEqual(0u, SettingsGroup.ResolveSeed(LevelRules.NullSeed, LevelRules.NullSeed));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetDefault_CarriesLaunchOverride()
        {
            var group = new SettingsGroup();
            group.SetDefault(LaunchSeed);

            Assert.AreEqual((uint)LaunchSeed, group.Seed);
            Assert.AreEqual(FrameRules.MinFramerate, group.Framerate);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValidSeed_ZeroAloneIsInvalid()
        {
            Assert.IsFalse(LevelRules.IsValidSeed(LevelRules.NullSeed));
            Assert.IsTrue(LevelRules.IsValidSeed(1));
            Assert.IsTrue(LevelRules.IsValidSeed(int.MaxValue));
        }

        // The two ranges are easy to conflate, and conflating them is what lets a "Randomize" button
        // hand back 0 - a number that reads as "unseeded" one level load later.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SeedRanges_InputAcceptsNull_ValidDoesNot()
        {
            Assert.IsTrue(LevelRules.IsSeedInput(LevelRules.NullSeed));
            Assert.IsFalse(LevelRules.IsValidSeed(LevelRules.NullSeed));

            Assert.IsFalse(LevelRules.IsSeedInput(-1));
            Assert.IsFalse(LevelRules.IsValidSeed(-1));

            Assert.IsTrue(LevelRules.IsSeedInput(LevelRules.MaxValidSeed));
            Assert.IsTrue(LevelRules.IsValidSeed(LevelRules.MinValidSeed));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClampSeed_FoldsNegativesToNull_KeepsEverythingElse()
        {
            Assert.AreEqual(LevelRules.MinSeed, LevelRules.ClampSeed(-42));
            Assert.AreEqual(LevelRules.NullSeed, LevelRules.ClampSeed(LevelRules.NullSeed));
            Assert.AreEqual(12345, LevelRules.ClampSeed(12345));
            Assert.AreEqual(LevelRules.MaxValidSeed, LevelRules.ClampSeed(LevelRules.MaxValidSeed));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AssertSeed_RejectsNullAndNegative()
        {
            Assert.Throws<System.Exception>(() => LevelRules.AssertSeed(LevelRules.NullSeed));
            Assert.Throws<System.Exception>(() => LevelRules.AssertSeed(-1));
            Assert.DoesNotThrow(() => LevelRules.AssertSeed(LevelRules.MinValidSeed));

            Assert.Throws<System.Exception>(() => LevelRules.AssertSeedInput(-1));
            Assert.DoesNotThrow(() => LevelRules.AssertSeedInput(LevelRules.NullSeed));
        }

        // Every Randomize button and the generated tier all go through this one method, so this is
        // the single place the guarantee has to hold.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void GenerateSeed_AlwaysInsideValidRange()
        {
            for (var i = 0; i < 256; i++)
            {
                var seed = SettingsGroup.GenerateSeed();

                Assert.GreaterOrEqual(seed, LevelRules.MinValidSeed);
                Assert.LessOrEqual(seed, LevelRules.MaxValidSeed);
                Assert.IsTrue(LevelRules.IsValidSeed(seed));
            }
        }
    }
}
