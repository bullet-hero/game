using System;
using BH.SDK.Models.Achievements;
using BH.Services.Shared.Achievements;
using NUnit.Framework;
using static BH.Services.Shared.Tests.Achievements.AchievementFactsBuilder;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementEvaluatorTests
    {
        private static readonly DateTime Now = new(2026, 10, 14, 12, 0, 0, DateTimeKind.Utc);

        private static readonly AchievementDefinition Deaths =
            new("deaths_3", AchievementGroup.Persistence, AchievementMetric.TotalDeaths, 3, 5);

        private static readonly AchievementDefinition Unset =
            new("unset", AchievementGroup.Avatar, AchievementMetric.DistanceMoved, 0, 5);

        [TestCase(2, false)]
        [TestCase(3, true)]
        [TestCase(4, true)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AThreshold_IsMetFromItsValueOn(int deaths, bool met)
        {
            var facts = With();
            facts.Global.Totals.TotalDeaths = deaths;

            var record = new AchievementsRecord();
            var unlocked = AchievementEvaluator.Evaluate(new[] { Deaths }, facts, record, Now);

            Assert.AreEqual(met, unlocked.Contains(Deaths.Id));
            Assert.AreEqual(met, record.IsUnlocked(Deaths.Id));
            if (met) Assert.AreEqual(Now, record.Find(Deaths.Id).UnlockedUtc);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASecondPass_UnlocksNothing()
        {
            var facts = With();
            facts.Global.Totals.TotalDeaths = 10;
            var record = new AchievementsRecord();

            AchievementEvaluator.Evaluate(new[] { Deaths }, facts, record, Now);
            var second = AchievementEvaluator.Evaluate(new[] { Deaths }, facts, record, Now.AddHours(1));

            CollectionAssert.IsEmpty(second);
            Assert.AreEqual(Now, record.Find(Deaths.Id).UnlockedUtc);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnUnlock_IsNeverRemovedWhenTheConditionStopsHolding()
        {
            var record = new AchievementsRecord();
            record.Add(Deaths.Id, Now);

            AchievementEvaluator.Evaluate(new[] { Deaths }, With(), record, Now);

            Assert.IsTrue(record.IsUnlocked(Deaths.Id));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AThresholdNotSet_NeverUnlocks()
        {
            var facts = With();
            facts.Global.Avatar.TotalDistanceMoved = 1e9;

            CollectionAssert.IsEmpty(AchievementEvaluator.Evaluate(new[] { Unset }, facts,
                new AchievementsRecord(), Now));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Progress_IsCappedAtTheThreshold()
        {
            var facts = With();
            facts.Global.Totals.TotalDeaths = 2;
            Assert.AreEqual(2, AchievementEvaluator.Progress(Deaths, facts).Value);

            facts.Global.Totals.TotalDeaths = 30;
            var progress = AchievementEvaluator.Progress(Deaths, facts);

            Assert.AreEqual(3, progress.Value);
            Assert.AreEqual(3, progress.Threshold);
            Assert.AreEqual(1f, progress.Fraction);
        }
    }
}
