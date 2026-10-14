using System;
using System.Collections;
using System.IO;
using System.Linq;
using System.Text;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Achievements;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.SDK.Versions;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Cloud;
using BH.Services.Shared;
using BH.Services.Shared.Cloud;
using BH.Services.Shared.Progress;
using BH.Services.Shared.Storage;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests.Cloud
{
    // Two machines on one account: two temp profile roots over one InMemoryCloudStore.
    public class CloudSyncServiceTests
    {
        private const string SettingsName = "settings.json";
        private const string GlobalName = "stats/statistics.json";

        private static readonly SerializationService Serialization = new();

        private string _temp;
        private InMemoryCloudStore _cloud;

        [SetUp]
        public void SetUp()
        {
            _temp = Path.Combine(Path.GetTempPath(), "bh-cloud-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_temp);
            _cloud = new InMemoryCloudStore();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_temp)) Directory.Delete(_temp, true);
        }

        private sealed class Machine
        {
            public readonly string Root;
            public readonly CloudSyncState State = new();
            public readonly CloudSyncEngine Engine;
            public UserSettings Live = new();

            public Machine(string root, ICloudStore cloud)
            {
                Root = root;
                Directory.CreateDirectory(root);
                Engine = new CloudSyncEngine(root, cloud);
            }

            public CloudSyncReport Sync() => Engine.Reconcile(State, Live);

            public void Write(string relative, object value)
            {
                var path = Path.Combine(Root, relative);
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.WriteAllText(path, Serialization.SerializeData(value));
            }

            public T Read<T>(string relative) =>
                Serialization.DeserializeData<T>(File.ReadAllText(Path.Combine(Root, relative)));

            public void SaveSettings(DateTime modifiedUtc)
            {
                Write(SettingsName, Live);
                File.SetLastWriteTimeUtc(Path.Combine(Root, SettingsName), modifiedUtc);
            }

            public void Play(LevelId level, int attempts, int totalAttempts)
            {
                Write(LevelPath(level), new LevelStatistics(level) { Attempts = attempts });

                var global = new GameStatistics();
                global.Totals.TotalAttempts = totalAttempts;
                Write(Path.Combine("stats", "statistics.json"), global);
            }

            public void ClearStatistics() => Directory.Delete(Path.Combine(Root, "stats"), true);

            public bool HasStatistics(LevelId level) => File.Exists(Path.Combine(Root, LevelPath(level)));
        }

        private Machine NewMachine(string name) => new(Path.Combine(_temp, name), _cloud);

        private static string LevelPath(LevelId level) => Path.Combine("stats", level.value + ".json");

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AMachineLaunchingAfterAnother_HasItsCounters()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var level = LevelId.NewId();

            a.Play(level, 7, 7);
            a.Sync();
            var report = b.Sync();

            Assert.AreEqual(7, b.Read<LevelStatistics>(LevelPath(level)).Attempts);
            Assert.AreEqual(7, b.Read<GameStatistics>(Path.Combine("stats", "statistics.json")).Totals.TotalAttempts);
            Assert.IsTrue(report.StatisticsChanged);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TwoMachinesPlayingOffline_EndWithTheMaxOnBoth_AndASecondRoundChangesNothing()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var shared = LevelId.NewId();
            var onlyB = LevelId.NewId();

            a.Play(shared, 1, 1);
            a.Sync();
            b.Sync();

            a.Play(shared, 5, 5);
            b.Play(shared, 3, 3);
            b.Write(LevelPath(onlyB), new LevelStatistics(onlyB) { Attempts = 2 });

            a.Sync();
            var merge = b.Sync();
            a.Sync();

            Assert.Greater(merge.Merged, 0);
            foreach (var machine in new[] { a, b })
            {
                Assert.AreEqual(5, machine.Read<LevelStatistics>(LevelPath(shared)).Attempts);
                Assert.AreEqual(2, machine.Read<LevelStatistics>(LevelPath(onlyB)).Attempts);
                Assert.AreEqual(5, machine.Read<GameStatistics>(Path.Combine("stats", "statistics.json"))
                    .Totals.TotalAttempts);
            }

            var writes = _cloud.Writes.Count;
            var second = new[] { a.Sync(), b.Sync() };
            Assert.IsTrue(second.All(r => r.Pushed + r.Pulled + r.Merged == 0));
            Assert.AreEqual(writes, _cloud.Writes.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void DifferentUnlocksOnTwoMachines_EndAsBothOnBoth()
        {
            const string achievements = "stats/achievements.json";
            var early = new DateTime(2026, 10, 1, 0, 0, 0, DateTimeKind.Utc);
            var late = new DateTime(2026, 10, 9, 0, 0, 0, DateTimeKind.Utc);
            var a = NewMachine("a");
            var b = NewMachine("b");

            var onA = new AchievementsRecord();
            onA.Add("first_clear", late);
            onA.Add("streak_5", late);
            a.Write(achievements, onA);

            var onB = new AchievementsRecord();
            onB.Add("first_clear", early);
            onB.Add("tutorial_done", early);
            b.Write(achievements, onB);

            a.Sync();
            var merge = b.Sync();
            a.Sync();

            Assert.Greater(merge.Merged, 0);
            foreach (var machine in new[] { a, b })
            {
                var record = machine.Read<AchievementsRecord>(achievements);
                Assert.AreEqual(3, record.Unlocked.Count);
                Assert.AreEqual(early, record.Find("first_clear").UnlockedUtc);
                Assert.IsTrue(record.IsUnlocked("streak_5"));
                Assert.IsTrue(record.IsUnlocked("tutorial_done"));
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALanguageFromAnotherMachine_ArrivesWithoutItsResolution()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var start = DateTime.UtcNow.AddMinutes(-10);

            a.Live.General.Language = "en";
            a.Live.Graphics.Display.ResolutionWidth = 1920;
            a.SaveSettings(start);
            a.Sync();

            b.Live.General.Language = "en";
            b.Live.Graphics.Display.ResolutionWidth = 1280;
            b.SaveSettings(start);
            b.Sync();

            // A changes its screen first, offline; B changes the language later and syncs.
            a.Live.Graphics.Display.ResolutionWidth = 2560;
            a.SaveSettings(start.AddMinutes(1));
            b.Live.General.Language = "ru";
            b.SaveSettings(start.AddMinutes(2));
            b.Sync();

            var report = a.Sync();
            var settings = a.Read<UserSettings>(SettingsName);

            Assert.IsNotNull(report.PulledSettings);
            Assert.AreEqual("ru", settings.General.Language);
            Assert.AreEqual(2560, settings.Graphics.Display.ResolutionWidth);
            Assert.AreEqual(2560, report.PulledSettings.Graphics.Display.ResolutionWidth);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AScreenOnlyChange_IsNotPushedOverAnotherMachinesSettings()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var start = DateTime.UtcNow.AddMinutes(-10);

            a.SaveSettings(start);
            a.Sync();
            b.Sync();

            b.Live.General.Language = "ru";
            b.SaveSettings(start.AddMinutes(1));
            b.Sync();

            // Newer than B's change, but a change to nothing the cloud carries.
            a.Live.Graphics.Display.ResolutionWidth = 3840;
            a.SaveSettings(start.AddMinutes(2));
            a.Sync();

            Assert.AreEqual("ru", a.Read<UserSettings>(SettingsName).General.Language);
            Assert.AreEqual("ru",
                Serialization.DeserializeData<UserSettings>(Encoding.UTF8.GetString(_cloud.Read(SettingsName)))
                    .General.Language);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ACloudFileFromANewerBuild_IsNeitherAppliedNorOverwritten()
        {
            var a = NewMachine("a");
            a.Live.General.Language = "en";
            a.SaveSettings(DateTime.UtcNow);
            var localBefore = File.ReadAllBytes(Path.Combine(a.Root, SettingsName));

            var newer = Encoding.UTF8.GetBytes($"{{\"{Names.Generation}\":{ModelGenerations.Current + 1}," +
                                               $"\"{Names.Value}\":{{}}}}");
            _cloud.Put(SettingsName, newer, DateTime.UtcNow.AddDays(1));

            var report = a.Sync();

            CollectionAssert.Contains(report.Refused, SettingsName);
            Assert.IsNull(report.PulledSettings);
            CollectionAssert.AreEqual(localBefore, File.ReadAllBytes(Path.Combine(a.Root, SettingsName)));
            CollectionAssert.AreEqual(newer, _cloud.Read(SettingsName));
            CollectionAssert.IsEmpty(_cloud.Writes);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SuppressedSaves_PushNothing() => ReconcileAndClose(true).ToCoroutine();

        // The control: the same machine, unsuppressed, does push.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator UnsuppressedSaves_Push() => ReconcileAndClose(false).ToCoroutine();

        private async UniTask ReconcileAndClose(bool suppressed)
        {
            var root = Path.Combine(_temp, "machine");
            Directory.CreateDirectory(root);
            File.WriteAllText(Path.Combine(root, SettingsName), Serialization.SerializeData(new UserSettings()));

            var loader = new FileLoaderService(Serialization);
            var saves = new GameSavesService(loader);
            var statistics = new StatisticsService(new StatisticsStore(loader), null, null, null);
            var service = new CloudSyncService(loader, new GameData(), statistics, saves, new BusyGateService(),
                new LocalSettingsService(Path.Combine(_temp, "local.json")), null, null, null, null, null, null, null,
                null);

            try
            {
                if (suppressed) saves.Add(GameSavesSuppression.Manual);
                service.Initialize(_cloud, root);

                await service.ReconcileAsync();
                _cloud.RaiseClosing();

                if (suppressed) CollectionAssert.IsEmpty(_cloud.Writes);
                else CollectionAssert.Contains(_cloud.Writes, SettingsName);
            }
            finally
            {
                service.Dispose();
                statistics.Dispose();
                saves.Dispose();
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void StatisticsClearedOnOneMachine_AreClearedOnTheOther()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var level = LevelId.NewId();

            a.Play(level, 3, 3);
            a.Sync();
            b.Sync();

            a.ClearStatistics();
            a.Sync();
            var report = b.Sync();

            Assert.IsTrue(report.StatisticsChanged);
            Assert.IsFalse(b.HasStatistics(level));
            Assert.IsFalse(File.Exists(Path.Combine(b.Root, "stats", "statistics.json")));
            Assert.IsNull(_cloud.Read(GlobalName));

            a.Sync();
            Assert.IsFalse(a.HasStatistics(level));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AClear_KeepsWhatTheOtherMachinePlayedSince()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var level = LevelId.NewId();

            a.Play(level, 3, 3);
            a.Sync();
            b.Sync();

            a.ClearStatistics();
            b.Play(level, 9, 9);
            b.Sync();
            a.Sync();

            Assert.AreEqual(9, a.Read<LevelStatistics>(Path.Combine("stats", level.value + ".json")).Attempts);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheFinalPush_CarriesAClear()
        {
            var a = NewMachine("a");
            var level = LevelId.NewId();

            a.Play(level, 3, 3);
            a.Sync();
            a.ClearStatistics();
            a.Engine.PushAll(a.State);

            Assert.IsNull(_cloud.Read(GlobalName));
            Assert.IsFalse(_cloud.List().Any(f => f.Name.StartsWith("stats/")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AnEmptyStatisticsFile_IsRepairedFromTheCloud_NeverReadAsADelete()
        {
            var a = NewMachine("a");
            var level = LevelId.NewId();

            a.Play(level, 3, 3);
            a.Sync();
            File.WriteAllBytes(Path.Combine(a.Root, "stats", "statistics.json"), Array.Empty<byte>());
            a.Sync();

            Assert.IsNotNull(_cloud.Read(GlobalName));
            Assert.AreEqual(3, a.Read<GameStatistics>(Path.Combine("stats", "statistics.json")).Totals.TotalAttempts);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ADisabledStore_RefusesEveryPush_AndTheReportSaysSo()
        {
            var a = NewMachine("a");
            a.Play(LevelId.NewId(), 1, 1);
            _cloud.State = CloudStoreState.Disabled;

            var report = a.Sync();

            Assert.AreEqual(0, report.Pushed);
            CollectionAssert.IsEmpty(_cloud.Writes);
            Assert.IsNotEmpty(report.Failed);
        }
    }
}