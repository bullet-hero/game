using System;
using System.IO;
using BH.Core.Editor.Builtin;
using BH.Core.Models.Levels;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // THE ROUND TRIP, and it asserts both halves: that exactly one field moved, and that nothing
    // else did. The first is what makes a shipped level a different level from the author's working
    // copy - without it both would point at one stats/<levelId>.json. The second is what makes a
    // copy of a builtin level an exact copy rather than an approximation.
    //
    // Everything runs in temporaryCachePath: the baker's roots are parameters precisely so a test
    // never writes into persistentData or into Assets/.
    public class BuiltinLevelBakerTests
    {
        private DirectoryInfo _root;
        private DirectoryInfo _sourceRoot;
        private string _projectRoot;

        private static readonly LevelId SourceId = new(Guid.Parse("11111111-2222-3333-4444-555555555555"));
        private static readonly LevelId BuiltinId = new(Guid.Parse("66666666-7777-8888-9999-aaaaaaaaaaaa"));

        private const string Slug = "volcano";

        [SetUp]
        public void SetUp()
        {
            _root = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_Baker_" + Guid.NewGuid()));
            _sourceRoot = _root.CreateSubdirectory("levels");
            _projectRoot = Path.Combine(_root.FullName, "project-levels");
            Directory.CreateDirectory(_projectRoot);
        }

        [TearDown]
        public void TearDown()
        {
            if (_root.Exists) _root.Delete(recursive: true);
        }

        private static BuiltinLevelBakeEntry Entry()
            => new(Slug, SourceId.value.ToString(), BuiltinId.value.ToString());

        private string SourceFolder()
            => Path.Combine(_sourceRoot.FullName, SourceId.value.ToString());

        private string ShippedFolder() => Path.Combine(_projectRoot, Slug);

        private void WriteSourceLevel()
        {
            var folder = Directory.CreateDirectory(SourceFolder());

            var meta = new LevelMeta
            {
                LevelId = SourceId,
                LevelName = new StringValue { Value = "Volcano" },
            };

            var serialization = new SerializationService();
            File.WriteAllBytes(Path.Combine(folder.FullName, "metadata.json"),
                serialization.SerializeEnvelope(meta, SerializationType.Json));

            // Anything that is not the metadata is copied byte for byte, so a level document and a
            // binary resource are both represented here.
            File.WriteAllText(Path.Combine(folder.FullName, "level.json"), "{\"not\":\"parsed\"}");
            File.WriteAllBytes(Path.Combine(folder.FullName, "audio.ogg"), new byte[] { 1, 2, 3, 250 });
        }

        private static LevelId ReadLevelId(string folder)
        {
            var bytes = File.ReadAllBytes(Path.Combine(folder, "metadata.json"));
            return new SerializationService()
                .DeserializeEnvelope<LevelMeta>(bytes, SerializationType.Json).LevelId;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Sync_StampsTheBuiltinId_AndCopiesEverythingElseVerbatim()
        {
            WriteSourceLevel();
            var report = new BuiltinLevelBaker.Report();

            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);

            Assert.IsTrue(report.Ok, report.ToString());
            Assert.AreEqual(BuiltinId, ReadLevelId(ShippedFolder()), "the shipped level ships under its own id");

            AssertFileIdentical("level.json");
            AssertFileIdentical("audio.ogg");
        }

        private void AssertFileIdentical(string name)
        {
            Assert.AreEqual(File.ReadAllBytes(Path.Combine(SourceFolder(), name)),
                File.ReadAllBytes(Path.Combine(ShippedFolder(), name)),
                $"{name} must be copied byte for byte");
        }

        // Sync then Restore: the id comes back, and nothing else moved. The metadata is compared
        // after a first Sync rather than against the original file, because reading and writing it
        // as a model also normalises it to the current LevelMeta - see the baker's own header.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void SyncThenRestore_ReturnsTheSourceId_AndChangesNothingElse()
        {
            WriteSourceLevel();
            var report = new BuiltinLevelBaker.Report();

            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);
            var normalized = File.ReadAllBytes(Path.Combine(SourceFolder(), "metadata.json"));
            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);
            var shipped = File.ReadAllBytes(Path.Combine(ShippedFolder(), "metadata.json"));

            BuiltinLevelBaker.Restore(Entry(), report, _sourceRoot, _projectRoot);

            Assert.IsTrue(report.Ok, report.ToString());
            Assert.AreEqual(SourceId, ReadLevelId(SourceFolder()), "the author's own id comes back");
            AssertFileIdentical("level.json");
            AssertFileIdentical("audio.ogg");

            // The only difference between the two metadata files is the id, so replacing one id with
            // the other makes them equal byte for byte.
            var restored = File.ReadAllBytes(Path.Combine(SourceFolder(), "metadata.json"));
            Assert.AreEqual(
                Swap(shipped, BuiltinId.value.ToString(), SourceId.value.ToString()), restored,
                "nothing but the level id may differ between the two directions");
            Assert.AreEqual(normalized.Length, restored.Length, "a second pass changes nothing further");
        }

        private static byte[] Swap(byte[] bytes, string from, string to)
            => System.Text.Encoding.UTF8.GetBytes(
                System.Text.Encoding.UTF8.GetString(bytes).Replace(from, to));

        // A resource genuinely gone from the level is dropped rather than left behind, or the build
        // would keep shipping a file the level no longer references.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public void Sync_DropsAFileThatLeftTheLevel()
        {
            WriteSourceLevel();
            var report = new BuiltinLevelBaker.Report();
            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);

            File.Delete(Path.Combine(SourceFolder(), "audio.ogg"));
            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);

            Assert.IsFalse(File.Exists(Path.Combine(ShippedFolder(), "audio.ogg")));
            Assert.IsTrue(File.Exists(Path.Combine(ShippedFolder(), "level.json")));
        }

        // The refusal a player would otherwise find: one id for both means one statistics file for
        // both, on the machine of the person most likely to have both installed.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Sync_SameIdTwice_IsRefused()
        {
            WriteSourceLevel();
            var report = new BuiltinLevelBaker.Report();
            var entry = new BuiltinLevelBakeEntry(Slug, SourceId.value.ToString(), SourceId.value.ToString());

            BuiltinLevelBaker.Sync(entry, report, _sourceRoot, _projectRoot);

            Assert.IsFalse(report.Ok);
            Assert.IsFalse(Directory.Exists(ShippedFolder()), "nothing may be written on a refusal");
        }

        [TestCase("volcano", true)]
        [TestCase("boss-2", true)]
        [TestCase("my_level", true)]
        [TestCase("вулкан", false)]
        [TestCase("my level", false)]
        [TestCase("", false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsValidSlug_NamesAFolderAndAKey(string slug, bool expected)
        {
            Assert.AreEqual(expected, BuiltinLevelBaker.IsValidSlug(slug));
        }

        // The index is written from what is actually on disk, so an entry whose folder never landed
        // cannot advertise a level the build does not carry.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void BuildIndexJson_ListsOnlyWhatWasCopied()
        {
            WriteSourceLevel();
            var report = new BuiltinLevelBaker.Report();
            BuiltinLevelBaker.Sync(Entry(), report, _sourceRoot, _projectRoot);

            var missing = new BuiltinLevelBakeEntry("absent", SourceId.value.ToString(),
                BuiltinId.value.ToString());
            var excluded = new BuiltinLevelBakeEntry(Slug, SourceId.value.ToString(),
                BuiltinId.value.ToString(), include: false);

            var index = BuiltinLevelIndex.Parse(
                BuiltinLevelBaker.BuildIndexJson(new[] { Entry(), missing }, _projectRoot));

            Assert.AreEqual(1, index.Levels.Count);
            Assert.AreEqual(Slug, index.Levels[0].Slug);
            Assert.AreEqual(SerializationType.Json, index.Levels[0].ResolveMetaFormat());

            var withoutExcluded = BuiltinLevelIndex.Parse(
                BuiltinLevelBaker.BuildIndexJson(new[] { excluded }, _projectRoot));
            Assert.AreEqual(0, withoutExcluded.Levels.Count, "an excluded entry keeps its folder but leaves the index");
        }
    }
}
