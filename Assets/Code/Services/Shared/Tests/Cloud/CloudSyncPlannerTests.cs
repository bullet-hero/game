using System;
using BH.Services.Shared.Cloud;
using NUnit.Framework;

namespace BH.Services.Shared.Tests.Cloud
{
    public class CloudSyncPlannerTests
    {
        private const string A = "a";
        private const string B = "b";
        private const string C = "c";

        private static readonly DateTime Older = new(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
        private static readonly DateTime Newer = new(2026, 10, 2, 0, 0, 0, DateTimeKind.Utc);

        private static CloudFileHashes Recorded(string local, string cloud) => new() { Local = local, Cloud = cloud };

        private static CloudSyncAction Plan(CloudFileKind kind, string local, string cloud, CloudFileHashes recorded,
            DateTime localTime = default, DateTime cloudTime = default, bool cloudIsNewer = false) =>
            CloudSyncPlanner.Plan(new CloudSyncInput(kind, local, cloud, recorded, localTime, cloudTime,
                cloudIsNewer));

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NothingChanged_DoesNothing(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, A, A, Recorded(A, A)));
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, A, B, Recorded(A, B)));
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, null, null, null));
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, null, null, Recorded(A, A)));
        }

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyLocalChanged_Pushes(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Push, Plan(kind, B, A, Recorded(A, A)));
        }

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyCloudChanged_Pulls(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Pull, Plan(kind, A, B, Recorded(A, A)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothChanged_Statistics_Merge()
        {
            Assert.AreEqual(CloudSyncAction.Merge, Plan(CloudFileKind.Statistics, B, C, Recorded(A, A)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothChanged_Settings_NewerWins()
        {
            Assert.AreEqual(CloudSyncAction.Pull,
                Plan(CloudFileKind.Settings, B, C, Recorded(A, A), Older, Newer));
            Assert.AreEqual(CloudSyncAction.Push,
                Plan(CloudFileKind.Settings, B, C, Recorded(A, A), Newer, Older));
        }

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BothChangedToTheSameBytes_DoesNothing(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, B, B, Recorded(A, A)));
            Assert.AreEqual(CloudSyncAction.Nothing, Plan(kind, B, B, null));
        }

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeverSynced_OneSidedFile_GoesToTheOtherSide(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Pull, Plan(kind, null, A, null));
            Assert.AreEqual(CloudSyncAction.Push, Plan(kind, A, null, null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NeverSynced_BothSidesDiffer_ResolveAsBothChanged()
        {
            Assert.AreEqual(CloudSyncAction.Merge, Plan(CloudFileKind.Statistics, A, B, null));
            Assert.AreEqual(CloudSyncAction.Pull, Plan(CloudFileKind.Settings, A, B, null, Older, Newer));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SettingsLostOnOneSide_AreRestoredFromTheOther()
        {
            Assert.AreEqual(CloudSyncAction.Pull, Plan(CloudFileKind.Settings, null, A, Recorded(A, A)));
            Assert.AreEqual(CloudSyncAction.Push, Plan(CloudFileKind.Settings, A, null, Recorded(A, A)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StatisticsDeletedOnOneSide_AreDeletedOnTheOther()
        {
            Assert.AreEqual(CloudSyncAction.DeleteCloud, Plan(CloudFileKind.Statistics, null, A, Recorded(A, A)));
            Assert.AreEqual(CloudSyncAction.DeleteLocal, Plan(CloudFileKind.Statistics, A, null, Recorded(A, A)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AStatisticsDelete_LosesToAChangeOnTheOtherSide()
        {
            Assert.AreEqual(CloudSyncAction.Pull, Plan(CloudFileKind.Statistics, null, C, Recorded(A, A)));
            Assert.AreEqual(CloudSyncAction.Push, Plan(CloudFileKind.Statistics, C, null, Recorded(A, A)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void StatisticsNeverSyncedHere_AreCopiedNotDeleted()
        {
            Assert.AreEqual(CloudSyncAction.Pull, Plan(CloudFileKind.Statistics, null, A, null));
            Assert.AreEqual(CloudSyncAction.Push, Plan(CloudFileKind.Statistics, A, null, null));
        }

        [TestCase(CloudFileKind.Settings)]
        [TestCase(CloudFileKind.Statistics)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACloudFileFromANewerBuild_IsRefusedWhateverElseHolds(CloudFileKind kind)
        {
            Assert.AreEqual(CloudSyncAction.Refuse, Plan(kind, B, C, Recorded(A, A), cloudIsNewer: true));
            Assert.AreEqual(CloudSyncAction.Refuse, Plan(kind, B, A, Recorded(A, A), cloudIsNewer: true));
            Assert.AreEqual(CloudSyncAction.Refuse, Plan(kind, null, C, null, cloudIsNewer: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyStatistics_EverDelete_AndOnlyWhatTheyRecordedOnBothSides()
        {
            foreach (CloudFileKind kind in Enum.GetValues(typeof(CloudFileKind)))
            foreach (var local in new[] { null, A, B })
            foreach (var cloud in new[] { null, A, C })
            foreach (var recorded in new[] { null, Recorded(A, A), Recorded(null, A), Recorded(A, null) })
            {
                var action = Plan(kind, local, cloud, recorded, Older, Newer);
                if (local == null) Assert.AreNotEqual(CloudSyncAction.Push, action);
                if (cloud == null) Assert.AreNotEqual(CloudSyncAction.Pull, action);

                if (action is CloudSyncAction.DeleteCloud or CloudSyncAction.DeleteLocal)
                {
                    Assert.AreEqual(CloudFileKind.Statistics, kind);
                    Assert.AreEqual(A, recorded?.Local);
                    Assert.AreEqual(A, recorded?.Cloud);
                }
            }
        }

        private static CloudLevelAction Level(string local, string cloud, CloudFileHashes recorded,
            DateTime localTime = default, DateTime cloudTime = default, bool cloudDeleted = false,
            bool deletedHere = false) =>
            CloudSyncPlanner.PlanLevel(new CloudLevelInput(local, cloud, recorded, localTime, cloudTime,
                cloudDeleted, deletedHere));

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelMadeOnOneSide_GoesToTheOther()
        {
            Assert.AreEqual(CloudLevelAction.Push, Level(A, null, null));
            Assert.AreEqual(CloudLevelAction.Pull, Level(null, A, null));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelChangedOnOneSide_FollowsThatSide()
        {
            Assert.AreEqual(CloudLevelAction.Nothing, Level(A, B, Recorded(A, B)));
            Assert.AreEqual(CloudLevelAction.Push, Level(C, B, Recorded(A, B)));
            Assert.AreEqual(CloudLevelAction.Pull, Level(A, C, Recorded(A, B)));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelChangedOnBothSides_TheNewerDocumentWinsWhole()
        {
            Assert.AreEqual(CloudLevelAction.Pull, Level(C, C + A, Recorded(A, B), Older, Newer));
            Assert.AreEqual(CloudLevelAction.Push, Level(C, C + A, Recorded(A, B), Newer, Older));
            Assert.AreEqual(CloudLevelAction.Nothing, Level(C, C + A, null, Newer, Newer));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelDeletedHere_BecomesATombstoneWhateverTheCloudHolds()
        {
            Assert.AreEqual(CloudLevelAction.Tombstone, Level(null, A, Recorded(A, A), deletedHere: true));
            Assert.AreEqual(CloudLevelAction.Tombstone, Level(null, C, Recorded(A, A), deletedHere: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ATombstone_DeletesTheLocalCopy_AndNothingWithoutOne()
        {
            Assert.AreEqual(CloudLevelAction.DeleteLocal, Level(A, null, Recorded(A, A), cloudDeleted: true));
            Assert.AreEqual(CloudLevelAction.DeleteLocal, Level(C, null, Recorded(A, A), cloudDeleted: true));
            Assert.AreEqual(CloudLevelAction.Nothing, Level(null, null, null, cloudDeleted: true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALevelGoneFromThisDiskWithoutADelete_IsRestored()
        {
            Assert.AreEqual(CloudLevelAction.Pull, Level(null, A, Recorded(A, A)));
        }
    }
}
