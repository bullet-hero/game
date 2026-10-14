using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using BH.SDK.Models.Statistics;
using BH.Services.Editor.Localization;
using BH.Services.Shared.Achievements;
using BH.Shared.Utils;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementCatalogTests
    {
        // Play Games' own limits: at most 200 achievements, points in fives, at most 1000 in total.
        private const int MaxEntries = 200;
        private const int MaxPoints = 1000;
        private const int PointStep = 5;

        private static readonly Regex IdShape = new("^[a-z0-9_]{1,64}$");

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryId_IsUniqueAndOfTheSteamShape()
        {
            var ids = AchievementCatalog.All.Select(d => d.Id).ToList();

            CollectionAssert.AllItemsAreUnique(ids);
            foreach (var id in ids) StringAssert.IsMatch(IdShape.ToString(), id);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryThreshold_IsSet()
        {
            var unset = AchievementCatalog.All.Where(d => d.Threshold <= 0).Select(d => d.Id).ToList();

            CollectionAssert.IsEmpty(unset, "Achievements whose threshold is not set yet.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ThePoints_FitPlayGames()
        {
            Assert.LessOrEqual(AchievementCatalog.All.Count, MaxEntries);
            Assert.LessOrEqual(AchievementCatalog.All.Sum(d => d.Points), MaxPoints);
            foreach (var definition in AchievementCatalog.All)
            {
                Assert.Greater(definition.Points, 0, definition.Id);
                Assert.AreEqual(0, definition.Points % PointStep, definition.Id);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryMetric_IsEvaluated()
        {
            var facts = new AchievementFacts(new GameStatistics());

            foreach (AchievementMetric metric in Enum.GetValues(typeof(AchievementMetric)))
                Assert.DoesNotThrow(() => AchievementMetrics.Evaluate(metric, facts), metric.ToString());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryDerivedKey_MatchesTheGrammar()
        {
            foreach (var key in AllKeys())
                Assert.IsTrue(LocalizationKeyFormat.IsValid(key, out var reason), $"{key}: {reason}");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void EveryKey_HasAnEnglishValue()
        {
            var collection = LocalizationTable.Find();
            Assert.IsNotNull(collection, "The string table collection did not resolve.");
            var english = LocalizationTable.GetTable(collection, "en");
            Assert.IsNotNull(english, "The English table did not resolve.");

            var missing = new List<string>();
            foreach (var key in AllKeys())
            {
                var entry = english.GetEntry(key);
                if (entry == null || string.IsNullOrEmpty(entry.Value)) missing.Add(key);
            }

            CollectionAssert.IsEmpty(missing, "Achievement keys with no English value.");
        }

        private static IEnumerable<string> AllKeys()
        {
            foreach (var definition in AchievementCatalog.All)
            {
                yield return definition.NameKey;
                yield return definition.DescriptionKey;
            }

            foreach (AchievementGroup group in Enum.GetValues(typeof(AchievementGroup)))
                yield return AchievementKeys.Group(group);

            yield return AchievementKeys.HiddenName;
            yield return AchievementKeys.HiddenDescription;
        }
    }
}
