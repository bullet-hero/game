using System;
using System.IO;
using System.Linq;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.Services.Root.Services.Cloud;
using BH.Services.Shared.Cloud;
using NUnit.Framework;

namespace BH.Services.Root.Tests.Cloud
{
    // Two machines on one account, levels only: two temp profile roots over one InMemoryCloudStore.
    public class CloudLevelSyncTests
    {
        private const string Folder = "my-level";

        private static readonly SerializationService Serialization = new();
        private static readonly DateTime Start = new(2026, 10, 1, 12, 0, 0, DateTimeKind.Utc);

        private string _temp;
        private InMemoryCloudStore _cloud;

        [SetUp]
        public void SetUp()
        {
            _temp = Path.Combine(Path.GetTempPath(), "bh-cloud-levels-" + Guid.NewGuid().ToString("N"));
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
            public LevelId Open = LevelId.Null;

            public Machine(string root, ICloudStore cloud)
            {
                Root = root;
                Directory.CreateDirectory(root);
                Engine = new CloudSyncEngine(root, cloud, id => id == Open);
            }

            public CloudSyncReport Sync() => Engine.Reconcile(State, new UserSettings());

            public string LevelPath(string folder = Folder) => Path.Combine(Root, "levels", folder);

            public void Save(LevelId id, string content, DateTime modifiedUtc, string folder = Folder)
            {
                var path = LevelPath(folder);
                Directory.CreateDirectory(Path.Combine(path, "audio"));
                File.WriteAllBytes(Path.Combine(path, "metadata.json"),
                    Serialization.SerializeEnvelope(new LevelMeta { LevelId = id }, SerializationType.Json));
                File.WriteAllText(Path.Combine(path, "level.json"), content);
                File.WriteAllBytes(Path.Combine(path, "audio", "song.ogg"), new byte[] { 1, 2, 3 });
                File.SetLastWriteTimeUtc(Path.Combine(path, "level.json"), modifiedUtc);
            }

            public string Document(string folder = Folder) => File.ReadAllText(Path.Combine(LevelPath(folder), "level.json"));

            public string[] Backups(LevelId id)
            {
                var directory = Path.Combine(Root, "backups", id.value.ToString());
                return Directory.Exists(directory)
                    ? Directory.GetFiles(directory).Select(File.ReadAllText).ToArray()
                    : Array.Empty<string>();
            }

            public void Delete(LevelId id, string folder = Folder)
            {
                Directory.Delete(LevelPath(folder), true);
                State.PendingTombstones.Add(id.value.ToString("N"));
            }
        }

        private Machine NewMachine(string name) => new(Path.Combine(_temp, name), _cloud);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelMadeOnOneMachine_AppearsOnTheOther_WithItsDocumentTime()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            a.Sync();
            var report = b.Sync();

            Assert.IsTrue(report.LevelsChanged);
            Assert.AreEqual("v1", b.Document());
            Assert.IsTrue(File.Exists(Path.Combine(b.LevelPath(), "audio", "song.ogg")));
            Assert.AreEqual(Start, File.GetLastWriteTimeUtc(Path.Combine(b.LevelPath(), "level.json")));

            var again = new[] { a.Sync(), b.Sync() };
            Assert.IsTrue(again.All(r => r.Pushed + r.Pulled == 0 && !r.LevelsChanged));
        }

        [TestCase(true)]
        [TestCase(false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelEditedOnBoth_TheNewerWins_AndTheLoserIsABackupWhereItLost(bool olderSyncsFirst)
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            a.Sync();
            b.Sync();

            a.Save(id, "older", Start.AddMinutes(1));
            b.Save(id, "newer", Start.AddMinutes(2));

            if (olderSyncsFirst) a.Sync();
            b.Sync();
            a.Sync();
            b.Sync();

            Assert.AreEqual("newer", a.Document());
            Assert.AreEqual("newer", b.Document());
            CollectionAssert.Contains(a.Backups(id), "older");
            CollectionAssert.IsEmpty(b.Backups(id));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelDeletedOnOneMachine_IsGoneOnTheOther_AndKeptAsItsBackup()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            a.Sync();
            b.Sync();

            a.Delete(id);
            a.Sync();
            var report = b.Sync();

            Assert.IsTrue(report.LevelsChanged);
            Assert.IsFalse(Directory.Exists(b.LevelPath()));
            CollectionAssert.Contains(b.Backups(id), "v1");
            Assert.IsFalse(_cloud.List().Any(f => CloudPaths.LevelFolderOf(f.Name) != null));

            a.Sync();
            b.Sync();
            Assert.IsFalse(Directory.Exists(a.LevelPath()));
            Assert.IsFalse(Directory.Exists(b.LevelPath()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelGoneWithoutADelete_IsRestored()
        {
            var a = NewMachine("a");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            a.Sync();
            Directory.Delete(a.LevelPath(), true);
            a.Sync();

            Assert.AreEqual("v1", a.Document());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void ALevelOverTheQuota_StaysLocal_AndIsReported()
        {
            var a = NewMachine("a");
            var id = LevelId.NewId();
            _cloud.QuotaRemainingBytes = 16;

            a.Save(id, "a level document larger than the whole quota", Start);
            var report = a.Sync();

            CollectionAssert.Contains(report.OverQuota, Folder);
            Assert.IsFalse(_cloud.List().Any(f => CloudPaths.LevelFolderOf(f.Name) != null));
            Assert.IsTrue(Directory.Exists(a.LevelPath()));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void AnEmptyFileInALevel_DoesNotStopItFromSyncing()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            File.WriteAllBytes(Path.Combine(a.LevelPath(), "empty.txt"), Array.Empty<byte>());
            a.Sync();
            b.Sync();

            Assert.AreEqual("v1", b.Document());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheOpenLevel_IsNeverReplacedUnderTheEditor()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Save(id, "v1", Start);
            a.Sync();
            b.Sync();
            a.Save(id, "v2", Start.AddMinutes(1));
            a.Sync();

            b.Open = id;
            var report = b.Sync();

            CollectionAssert.Contains(report.Deferred, id.value.ToString("N"));
            Assert.AreEqual("v1", b.Document());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TwoLevelsInFoldersOfOneName_DoNotOverwriteEachOther()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var first = LevelId.NewId();
            var second = LevelId.NewId();

            a.Save(first, "first", Start);
            b.Save(second, "second", Start);
            a.Sync();
            b.Sync();
            a.Sync();

            foreach (var machine in new[] { a, b })
            {
                var documents = Directory.GetDirectories(Path.Combine(machine.Root, "levels"))
                    .Select(d => File.ReadAllText(Path.Combine(d, "level.json"))).OrderBy(d => d).ToArray();
                CollectionAssert.AreEqual(new[] { "first", "second" }, documents);
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void TheFinalPush_UploadsALevel_ButPullsNothing()
        {
            var a = NewMachine("a");
            var b = NewMachine("b");
            var id = LevelId.NewId();

            a.Sync();
            b.Sync();
            a.Save(id, "v1", Start);
            a.Engine.PushAll(a.State);

            var report = b.Engine.PushAll(b.State);
            Assert.IsFalse(Directory.Exists(b.LevelPath()));
            Assert.AreEqual(0, report.Pulled);

            b.Sync();
            Assert.AreEqual("v1", b.Document());
        }
    }
}
