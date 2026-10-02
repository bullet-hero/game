using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Models.Collections;
using BH.Core.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    // ONE LIBRARY OVER SEVERAL ROOTS, exercised through themes: the four kinds share every line of
    // ResourceLibrary and differ only in the four members the test subclass below supplies, so one kind
    // pins all of them. The subclass exists only to move the personal folder off persistentData - the
    // shipped ThemeLibraryService reads PathUtils, which a test must never write into.
    //
    // [UnityTest] + ToCoroutine rather than a blocking wait - see StatisticsStorePrefetchTests' header.

    /// <summary> ResourceLibrary over a personal folder, a collection of the player's own and a
    /// read-only one. </summary>
    public class ResourceLibraryTests
    {
        private string _root;
        private DirectoryInfo _personal;
        private DirectoryInfo _local;
        private DirectoryInfo _foreign;
        private FileLoaderService _loader;

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-library-" + Guid.NewGuid().ToString("N"));
            _personal = new DirectoryInfo(Path.Combine(_root, "themes"));
            _local = new DirectoryInfo(Path.Combine(_root, "local"));
            _foreign = new DirectoryInfo(Path.Combine(_root, "foreign"));
            _personal.Create();
            _local.Create();
            _foreign.Create();
            _loader = new FileLoaderService(new SerializationService());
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
        public IEnumerator Fetch_LeavesOutAFileUnderAnotherIdsName_AndANonGuidName()
            => UniTask.ToCoroutine(async () =>
            {
                var good = Theme("good");
                var renamed = Theme("renamed");
                await _loader.SaveEnvelope(_personal, good.ThemeId.value.ToString(), good, SerializationType.Json);
                await _loader.SaveEnvelope(_personal, Guid.NewGuid().ToString(), renamed, SerializationType.Json);
                await _loader.SaveEnvelope(_personal, "notes", Theme("notes"), SerializationType.Json);

                var library = Library(Collections());
                await library.Fetch();

                Assert.AreEqual(1, library.Entries.Count);
                Assert.AreEqual(good.ThemeId, library.Entries[0].Model.ThemeId);
                Assert.AreEqual(CollectionSourceIds.Library, library.Entries[0].RootId);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Save_RefusesAnIdTheLibraryAlreadyHolds()
            => UniTask.ToCoroutine(async () =>
            {
                var library = Library(Collections());
                await library.Fetch();
                var theme = Theme("first");
                await library.Save(theme, SerializationType.Json);

                var refused = false;
                try
                {
                    await library.Save(new ThemeData(theme.ThemeId, "second"), SerializationType.Json);
                }
                catch (InvalidOperationException)
                {
                    refused = true;
                }

                Assert.IsTrue(refused, "a second Save under the same id must not overwrite silently");
                Assert.AreEqual(1, library.Entries.Count);
                Assert.AreEqual("first", library.ById[theme.ThemeId].Name);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ById_PrefersThePersonalLibrary_WhileEntriesListEveryCopy()
            => UniTask.ToCoroutine(async () =>
            {
                var id = new ThemeId(Guid.NewGuid());
                var collections = Collections();
                var collection = await collections.Create("ships it too");
                collection.Content.Resources.Themes[id] = new ThemeData(id, "theirs");
                await collections.Save(collection);

                await _loader.SaveEnvelope(_personal, id.value.ToString(), new ThemeData(id, "mine"), SerializationType.Json);

                var library = Library(Collections());
                await library.Fetch();

                Assert.AreEqual(2, library.Entries.Count);
                Assert.AreEqual("mine", library.ById[id].Name);
                Assert.IsNull(library.Find(id).Collection);
                Assert.IsTrue(library.Entries.Any(entry => entry.Collection != null && entry.Model.Name == "theirs"));
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Put_IntoACollectionOfOnesOwn_WritesItThere_AndTheLibraryFollows()
            => UniTask.ToCoroutine(async () =>
            {
                var collections = Collections();
                var library = Library(collections);
                await library.Fetch();
                var collection = await collections.Create("target");
                var theme = Theme("put");

                await library.Put(theme, collection, SerializationType.Json);

                var entry = library.Entries.Single();
                Assert.AreSame(collection, entry.Collection);
                Assert.IsTrue(entry.IsWritable);
                Assert.AreEqual(0, _personal.GetFiles().Length, "a Put into a collection must not touch the personal folder");

                var fresh = Collections();
                await fresh.Fetch();
                Assert.IsTrue(fresh.Entries.Single().Content.Resources.Themes.ContainsKey(theme.ThemeId));
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Put_OverAPersonalFile_KeepsTheFormatItHad()
            => UniTask.ToCoroutine(async () =>
            {
                var library = Library(Collections());
                await library.Fetch();
                var theme = Theme("before");
                await library.Save(theme, SerializationType.Blob);

                await library.Put(new ThemeData(theme.ThemeId, "after"), null, SerializationType.Json);

                var files = _personal.GetFiles();
                Assert.AreEqual(1, files.Length);
                Assert.AreEqual(SerializationType.Blob.ToFileExtension(), files[0].Extension);
                Assert.AreEqual(1, library.Entries.Count);
                Assert.AreEqual("after", library.ById[theme.ThemeId].Name);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Delete_RemovesAPersonalFile_AndAResourceOfAnOwnCollection()
            => UniTask.ToCoroutine(async () =>
            {
                var collections = Collections();
                var library = Library(collections);
                await library.Fetch();
                var collection = await collections.Create("own");
                await library.Put(Theme("in collection"), collection, SerializationType.Json);
                await library.Save(Theme("personal"), SerializationType.Json);
                Assert.AreEqual(2, library.Entries.Count);

                foreach (var entry in library.Entries.ToList()) await library.Delete(entry);

                Assert.AreEqual(0, library.Entries.Count);
                Assert.AreEqual(0, _personal.GetFiles().Length);

                var fresh = Collections();
                await fresh.Fetch();
                Assert.AreEqual(0, fresh.Entries.Single().Content.Resources.Themes.Count);
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Delete_OfAReadOnlyEntry_IsIgnored()
            => UniTask.ToCoroutine(async () =>
            {
                var theme = Theme("subscribed");
                var collections = Collections();
                var collection = await collections.Create("someone else's");
                collection.Content.Resources.Themes[theme.ThemeId] = theme;
                await collections.Save(collection);
                Directory.Move(collection.Directory.FullName, Path.Combine(_foreign.FullName, collection.Directory.Name));

                var library = Library(Collections());
                await library.Fetch();
                var entry = library.Entries.Single();
                Assert.IsFalse(entry.IsWritable);

                await library.Delete(entry);

                Assert.AreEqual(1, library.Entries.Count);
                var fresh = Collections();
                await fresh.Fetch();
                Assert.IsTrue(fresh.Entries.Single().Content.Resources.Themes.ContainsKey(theme.ThemeId));
            });

        private static ThemeData Theme(string name) => new(new ThemeId(Guid.NewGuid()), name);

        private CollectionsService Collections() => new(new CollectionSources(new List<ICollectionSource>
        {
            new DirectoryCollectionSource(CollectionSourceIds.Local, _local, isWritable: true, createIfMissing: true),
            new DirectoryCollectionSource(CollectionSourceIds.Workshop, _foreign, isWritable: false, createIfMissing: false),
        }));

        private TestThemeLibrary Library(CollectionsService collections) => new(_loader, collections, _personal);

        /// <summary> ThemeLibraryService with its personal folder moved to the test's own. </summary>
        private sealed class TestThemeLibrary : ResourceLibrary<ThemeId, ThemeData>
        {
            private readonly DirectoryInfo _folder;

            public TestThemeLibrary(FileLoaderService fileLoader, CollectionsService collections, DirectoryInfo folder)
                : base(fileLoader, collections) => _folder = folder;

            protected override DirectoryInfo Directory => _folder;
            protected override ThemeId IdOf(ThemeData model) => model.ThemeId;
            protected override Dictionary<ThemeId, ThemeData> KindOf(LevelResources resources) => resources.Themes;

            protected override bool TryParseId(string baseFileName, out ThemeId id)
            {
                var parsed = Guid.TryParse(baseFileName, out var guid);
                id = new ThemeId(guid);
                return parsed;
            }
        }
    }
}
