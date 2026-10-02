using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BH.Core.Models.Collections;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Models.Values;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Utils;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UniRx;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    // THE DEVICE HALF OF COLLECTIONS. What a collection holds, how it is planned into a level and how an
    // archive is laid out are BH.SDK.Tests' (CollectionTests); these pin what only CollectionsService
    // decides: which folders count, which may be written, what a scan does with a broken source, and
    // where an import lands. Every case works under its own temporary root, never persistentData.
    //
    // [UnityTest] + ToCoroutine rather than a blocking wait - see StatisticsStorePrefetchTests' header.

    /// <summary> CollectionsService over a writable and a read-only folder of collections. </summary>
    public class CollectionsServiceTests
    {
        private static readonly byte[] TextureBytes = Encoding.UTF8.GetBytes("not really a png");

        private string _root;
        private DirectoryInfo _local;
        private DirectoryInfo _foreign;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-collections-" + Guid.NewGuid().ToString("N"));
            _local = new DirectoryInfo(Path.Combine(_root, "local"));
            _foreign = new DirectoryInfo(Path.Combine(_root, "foreign"));
            _local.Create();
            _foreign.Create();
        }

        [TearDown]
        public void TearDown()
        {
            if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Fetch_ListsOnlyFoldersWithAManifest_AndTakesWritabilityFromTheSource()
            => UniTask.ToCoroutine(async () =>
            {
                var created = await Service().Create("mine");
                CopyDirectory(created.Directory, new DirectoryInfo(Path.Combine(_foreign.FullName, created.Directory.Name)));
                Directory.CreateDirectory(Path.Combine(_local.FullName, "not-a-collection"));

                var service = Service();
                await service.Fetch();

                Assert.AreEqual(2, service.Entries.Count);
                var local = service.Entries.Single(entry => entry.SourceId == CollectionSourceIds.Local);
                var foreign = service.Entries.Single(entry => entry.SourceId == CollectionSourceIds.Workshop);
                Assert.IsTrue(local.IsWritable);
                Assert.IsFalse(foreign.IsWritable);
                Assert.AreEqual(CollectionReadResult.Ok, local.Result);
                Assert.AreEqual(CollectionReadResult.Ok, foreign.Result);
                Assert.AreSame(local, service.Find(created.Content.Manifest.CollectionId),
                    "the writable source comes first, so its copy is the one Find answers");
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Fetch_ASourceThatThrows_CostsOnlyThatSource()
            => UniTask.ToCoroutine(async () =>
            {
                await Service().Create("survivor");

                var service = new CollectionsService(new CollectionSources(new List<ICollectionSource>
                {
                    new ThrowingSource(),
                    new DirectoryCollectionSource(CollectionSourceIds.Local, _local, isWritable: true, createIfMissing: true),
                }));
                await service.Fetch();

                Assert.AreEqual(1, service.Entries.Count);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Fetch_TheSameFolderOfferedByTwoSources_IsListedOnce()
            => UniTask.ToCoroutine(async () =>
            {
                await Service().Create("twice");

                var service = new CollectionsService(new CollectionSources(new List<ICollectionSource>
                {
                    new DirectoryCollectionSource("a", _local, isWritable: true, createIfMissing: false),
                    new DirectoryCollectionSource("b", _local, isWritable: false, createIfMissing: false),
                }));
                await service.Fetch();

                Assert.AreEqual(1, service.Entries.Count);
                Assert.AreEqual("a", service.Entries[0].SourceId);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Create_WritesAFolderNamedByItsId_ThatAFreshScanReadsBack()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();
                var updates = 0;
                using var subscription = service.EntriesUpdated.Subscribe(_ => updates++);

                var entry = await service.Create("named");

                var id = entry.Content.Manifest.CollectionId;
                Assert.AreEqual(CollectionsService.FolderName(id), entry.Directory.Name);
                Assert.IsTrue(DirectoryCollectionSource.HasManifest(entry.Directory));
                Assert.AreEqual(1, updates);

                var fresh = Service();
                await fresh.Fetch();
                var read = fresh.Find(id);
                Assert.IsNotNull(read);
                Assert.AreEqual("named", ((StringValue)read.Content.Manifest.Name).Value);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator AReadOnlyCollection_RefusesSaveDeleteAndMedia()
            => UniTask.ToCoroutine(async () =>
            {
                var created = await Service().Create("theirs");
                CopyDirectory(created.Directory, new DirectoryInfo(Path.Combine(_foreign.FullName, created.Directory.Name)));
                Directory.Delete(created.Directory.FullName, recursive: true);

                var service = Service();
                await service.Fetch();
                var foreign = service.Entries.Single();
                Assert.IsFalse(foreign.IsWritable);

                Assert.Throws<InvalidOperationException>(() => service.Delete(foreign));
                await AssertThrows<InvalidOperationException>(() => service.Save(foreign));
                await AssertThrows<InvalidOperationException>(() =>
                    service.AddMedia(foreign, ResourceType.Texture, "tex.png", TextureBytes).AsUniTask());

                Assert.IsTrue(foreign.Directory.Exists, "a refused delete must leave the folder alone");
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Delete_RemovesTheFolderAndTheEntry()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();
                var entry = await service.Create("doomed");

                service.Delete(entry);

                Assert.IsFalse(Directory.Exists(entry.Directory.FullName));
                Assert.AreEqual(0, service.Entries.Count);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Save_WritesAddedAndRemovedResourcesToDisk()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();
                var entry = await service.Create("themes");
                var kept = new ThemeData(new ThemeId(Guid.NewGuid()), "kept");
                var dropped = new ThemeData(new ThemeId(Guid.NewGuid()), "dropped");

                entry.Content.Resources.Themes[kept.ThemeId] = kept;
                entry.Content.Resources.Themes[dropped.ThemeId] = dropped;
                await service.Save(entry);

                entry.Content.Resources.Themes.Remove(dropped.ThemeId);
                await service.Save(entry);

                var fresh = Service();
                await fresh.Fetch();
                var themes = fresh.Entries.Single().Content.Resources.Themes;
                Assert.AreEqual(1, themes.Count);
                Assert.IsTrue(themes.ContainsKey(kept.ThemeId));
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ImportArchive_LandsUnderTheManifestId_AndReplacesOnlyWhenAsked()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();
                var entry = await service.Create("shipped");
                var theme = new ThemeData(new ThemeId(Guid.NewGuid()), "inside");
                entry.Content.Resources.Themes[theme.ThemeId] = theme;
                await service.Save(entry);

                using var archive = new MemoryStream();
                await service.ExportArchive(entry, archive, ArchiveFormat.Zip);
                var bytes = archive.ToArray();

                var refused = await service.ImportArchive(new MemoryStream(bytes), replaceExisting: false);
                Assert.AreEqual(CollectionsService.ImportOutcome.AlreadyExists, refused.Outcome);
                Assert.AreEqual(1, service.Entries.Count);

                var replaced = await service.ImportArchive(new MemoryStream(bytes), replaceExisting: true);
                Assert.AreEqual(CollectionsService.ImportOutcome.Imported, replaced.Outcome);
                Assert.AreEqual(1, service.Entries.Count, "a replace must not leave the old entry listed");

                service.Delete(replaced.Entry);
                var back = await service.ImportArchive(new MemoryStream(bytes), replaceExisting: false);
                Assert.AreEqual(CollectionsService.ImportOutcome.Imported, back.Outcome);
                Assert.AreEqual(entry.Directory.FullName, back.Entry.Directory.FullName);
                Assert.IsTrue(back.Entry.IsWritable);
                Assert.IsTrue(back.Entry.Content.Resources.Themes.ContainsKey(theme.ThemeId));
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ImportArchive_OfBytesThatAreNoArchive_IsRefused_AndWritesNothing()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();

                var (outcome, result, entry) = await service.ImportArchive(new MemoryStream(TextureBytes), false);

                Assert.AreEqual(CollectionsService.ImportOutcome.Refused, outcome);
                Assert.AreNotEqual(CollectionArchiveResult.Ok, result);
                Assert.IsNull(entry);
                Assert.AreEqual(0, _local.GetDirectories().Length);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator AddMedia_TheSameBytesTwice_IsOneEntry()
            => UniTask.ToCoroutine(async () =>
            {
                var service = Service();
                var entry = await service.Create("media");

                var first = await service.AddMedia(entry, ResourceType.Texture, "tex.png", TextureBytes);
                var second = await service.AddMedia(entry, ResourceType.Texture, "other-name.png", TextureBytes);

                Assert.IsTrue(first.Added);
                Assert.IsFalse(second.Added);
                Assert.AreEqual(first.Reference, second.Reference);
                Assert.AreEqual(1, entry.Content.Resources.Textures.Count);
                Assert.AreEqual(1, Directory.GetFiles(Path.Combine(entry.Directory.FullName, FileNames.MediaDirectory)).Length);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator CopyInto_WritesTheSelectionAndWhatItReaches_AndNothingElse()
            => UniTask.ToCoroutine(async () =>
            {
                var source = new LevelResources();
                var shape = new CompositeShape { ShapeId = new ShapeId(Guid.NewGuid()) };
                source.CompositeShapes.Add(shape.ShapeId, shape);

                var prefab = new Prefab { PrefabId = PrefabId.NewId() };
                var drawn = new ShapeObject { ObjectId = new ObjectId(1), ShapeId = shape.ShapeId };
                prefab.Objects.Add(drawn.ObjectId, drawn);
                source.Prefabs.Add(prefab.PrefabId, prefab);

                var theme = new ThemeData(new ThemeId(Guid.NewGuid()), "left behind");
                source.Themes.Add(theme.ThemeId, theme);

                var service = Service();
                var target = await service.Create("copies");
                await service.CopyInto(target, source, null, null, new[] { ResourceRef.Of(prefab.PrefabId) });

                var fresh = Service();
                await fresh.Fetch();
                var resources = fresh.Entries.Single().Content.Resources;
                Assert.IsTrue(resources.Prefabs.ContainsKey(prefab.PrefabId));
                Assert.IsTrue(resources.CompositeShapes.ContainsKey(shape.ShapeId));
                Assert.AreEqual(0, resources.Themes.Count);
            });

        private CollectionsService Service() => new(new CollectionSources(new List<ICollectionSource>
        {
            new DirectoryCollectionSource(CollectionSourceIds.Local, _local, isWritable: true, createIfMissing: true),
            new DirectoryCollectionSource(CollectionSourceIds.Workshop, _foreign, isWritable: false, createIfMissing: false),
        }));

        private static async UniTask AssertThrows<TException>(Func<UniTask> action) where TException : Exception
        {
            try
            {
                await action();
            }
            catch (TException)
            {
                return;
            }

            Assert.Fail($"Expected {typeof(TException).Name}.");
        }

        private static void CopyDirectory(DirectoryInfo from, DirectoryInfo to)
        {
            to.Create();
            foreach (var file in from.GetFiles()) file.CopyTo(Path.Combine(to.FullName, file.Name));
            foreach (var child in from.GetDirectories())
                CopyDirectory(child, new DirectoryInfo(Path.Combine(to.FullName, child.Name)));
        }

        private sealed class ThrowingSource : ICollectionSource
        {
            public string Id => "broken";
            public bool IsWritable => false;

            public UniTask CollectAsync(List<CollectionSourceEntry> output, CancellationToken token)
                => throw new IOException("unreadable");
        }
    }
}
