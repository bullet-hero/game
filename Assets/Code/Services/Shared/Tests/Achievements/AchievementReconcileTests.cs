using System;
using BH.SDK.Models.Achievements;
using BH.Services.Shared.Achievements;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Achievements
{
    public class AchievementReconcileTests
    {
        private static readonly DateTime Local = new(2026, 10, 10, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Remote = new(2026, 9, 1, 0, 0, 0, DateTimeKind.Utc);

        private static readonly AchievementDefinition[] Catalog =
        {
            new("a", AchievementGroup.Clears, AchievementMetric.FairClears, 1, 5),
            new("b", AchievementGroup.Clears, AchievementMetric.FairClears, 2, 5),
            new("c", AchievementGroup.Clears, AchievementMetric.FairClears, 3, 5),
        };

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APlatformUnlock_IsTakenWithThePlatformsDate()
        {
            var platform = new FakeAchievementPlatform().With("a", Remote).With("b", Remote);
            var record = new AchievementsRecord();
            record.Add("b", Local);

            var result = AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());

            Assert.AreEqual(Remote, record.Find("a").UnlockedUtc);
            Assert.AreEqual(Remote, record.Find("b").UnlockedUtc);
            CollectionAssert.AreEquivalent(new[] { "a", "b" }, result.Taken);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALocalUnlockThePlatformLacks_IsDropped_AndOwedAPushOnceReDerived()
        {
            var platform = new FakeAchievementPlatform().With("a");
            var record = new AchievementsRecord();
            record.Add("a", Local);

            var result = AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());

            Assert.IsFalse(record.IsUnlocked("a"));
            CollectionAssert.AreEqual(new[] { "a" }, result.Dropped);

            record.Add("a", Local);
            CollectionAssert.AreEqual(new[] { "a" }, AchievementReconcile.ToPush(Catalog, record, platform.Snapshot()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnEntryNotCreatedOnThePlatform_StaysLocalAndIsReported()
        {
            var platform = new FakeAchievementPlatform().With("a");
            var record = new AchievementsRecord();
            record.Add("c", Local);

            var result = AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());

            Assert.IsTrue(record.IsUnlocked("c"));
            CollectionAssert.AreEquivalent(new[] { "b", "c" }, result.Absent);
            CollectionAssert.IsEmpty(AchievementReconcile.ToPush(Catalog, record, platform.Snapshot()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnIdOutsideTheCatalog_IsNeverTouched()
        {
            var platform = new FakeAchievementPlatform().With("a");
            var record = new AchievementsRecord();
            record.Add("from_a_newer_build", Local);

            AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());

            Assert.IsTrue(record.IsUnlocked("from_a_newer_build"));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASecondReconcile_ChangesNothing()
        {
            var platform = new FakeAchievementPlatform().With("a", Remote).With("b").With("c");
            var record = new AchievementsRecord();
            record.Add("b", Local);

            AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());
            var once = record.Copy();
            var second = AchievementReconcile.Reconcile(Catalog, record, platform.Snapshot());

            Assert.AreEqual(once, record);
            CollectionAssert.IsEmpty(second.Taken);
            CollectionAssert.IsEmpty(second.Dropped);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APush_LeavesNothingOwed()
        {
            var platform = new FakeAchievementPlatform().With("a").With("b");
            var record = new AchievementsRecord();
            record.Add("a", Local);
            record.Add("b", Local);

            foreach (var id in AchievementReconcile.ToPush(Catalog, record, platform.Snapshot()))
                platform.Unlock(Array.Find(Catalog, d => d.Id == id));

            CollectionAssert.AreEquivalent(new[] { "a", "b" }, platform.Pushed);
            CollectionAssert.IsEmpty(AchievementReconcile.ToPush(Catalog, record, platform.Snapshot()));
        }
    }
}
