using System.Linq;
using BH.Services.Shared.Achievements;
using BH.Services.Shared.Build;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementCatalogFilterTests
    {
        private static readonly AchievementDefinition Everywhere =
            new("everywhere", AchievementGroup.Creator, AchievementMetric.LevelsCreated, 1, 5);

        private static readonly AchievementDefinition SteamOnly = new("steam_only", AchievementGroup.FirstSteps,
            AchievementMetric.LevelsCreated, 1, 5, channels: new[] { GameDistributionChannel.Steam });

        private static readonly AchievementDefinition Second =
            new("second", AchievementGroup.Creator, AchievementMetric.LevelsCreated, 2, 5);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AChannelLimitedEntry_IsListedOnlyOnItsChannels()
        {
            var all = new[] { Everywhere, SteamOnly };

            CollectionAssert.AreEqual(new[] { Everywhere, SteamOnly },
                AchievementCatalogFilter.For(all, GameDistributionChannel.Steam).ToArray());
            CollectionAssert.AreEqual(new[] { Everywhere },
                AchievementCatalogFilter.For(all, GameDistributionChannel.Independent).ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Sections_FollowTheGroupOrderThenTheCatalogOrder()
        {
            var sections = AchievementCatalogFilter.Sections(new[] { Everywhere, SteamOnly, Second });

            Assert.AreEqual(2, sections.Count);
            Assert.AreEqual(AchievementGroup.FirstSteps, sections[0].Group);
            Assert.AreEqual(AchievementGroup.Creator, sections[1].Group);
            CollectionAssert.AreEqual(new[] { Everywhere, Second }, sections[1].Entries.ToArray());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ThisBuild_ListsEveryEntryOfTheFirstCatalog()
        {
            Assert.AreEqual(AchievementCatalog.All.Count, AchievementCatalogFilter.ForThisBuild().Count);
        }
    }
}
