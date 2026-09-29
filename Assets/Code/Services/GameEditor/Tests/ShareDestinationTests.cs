using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using BH.Core.Models.Collections;
using BH.SDK.Models.Data;
using BH.SDK.Models.Enums.Resources;
using BH.SDK.Models.Objects;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Serialization;
using BH.SDK.Services.Archive;
using BH.SDK.Services.Collections;
using BH.SDK.Services.Content;
using BH.SDK.Utils;
using BH.Services.GameEditor.Services.Share;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // WHICH DESTINATION TAKES WHICH SUBJECT, and the one destination that has to invent a container: a single
    // resource shared as an archive is a collection of one, built in memory with its closure. Availability is
    // a build/device capability and is not reachable here; Supports is, and it needs none of the services a
    // destination is otherwise constructed with.
    public class ShareDestinationTests
    {
        private static readonly byte[] TextureBytes = Encoding.UTF8.GetBytes("not really a png");

        private static ShareSubject AResource(LevelResources source = null) =>
            ShareSubject.Resource("a theme", default, source ?? new LevelResources(), null, null, null);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyTheArchive_TakesASingleResource()
        {
            var archive = new ArchiveShareDestination(null, null, null, null, null, null, null, null);
            var afterbeat = new AfterbeatShareDestination(null, null, null, null, null);
            var steam = new SteamWorkshopShareDestination(null, null, null, null);

            Assert.IsTrue(archive.Supports(AResource()));
            Assert.IsFalse(afterbeat.Supports(AResource()));
            Assert.IsFalse(steam.Supports(AResource()));

            Assert.IsTrue(afterbeat.Supports(ShareSubject.Level("level")));
            Assert.IsTrue(steam.Supports(ShareSubject.Level("level")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ACollectionThatCouldNotBeRead_GoesNowhere()
        {
            var unread = new CollectionEntry("local", new DirectoryInfo(Path.GetTempPath()),
                Core.Models.Levels.LevelSourceConfidence.Confirmed, isWritable: true);
            var subject = ShareSubject.Of(unread, "broken");

            Assert.IsFalse(new ArchiveShareDestination(null, null, null, null, null, null, null, null).Supports(subject));
            Assert.IsFalse(new SteamWorkshopShareDestination(null, null, null, null).Supports(subject));
            Assert.IsFalse(new AfterbeatShareDestination(null, null, null, null, null).Supports(subject));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheRegistry_ListsEachDestinationOnce_ArchiveFirst()
        {
            var registry = new ShareDestinationRegistry(
                new ArchiveShareDestination(null, null, null, null, null, null, null, null),
                new AfterbeatShareDestination(null, null, null, null, null),
                new SteamWorkshopShareDestination(null, null, null, null));

            var ids = registry.All.Select(destination => destination.Id).ToList();
            Assert.AreEqual("archive", ids[0]);
            Assert.AreEqual(ids.Count, ids.Distinct().Count());
            for (var i = 0; i < registry.All.Count; i++) Assert.AreEqual(i, registry.IndexOf(registry.All[i]));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public async Task AResourceArchive_CarriesItsClosure_AndReadsBackAsACollection()
        {
            var source = new LevelResources();
            var folder = new MemoryContentStore("source");
            using (var stream = await folder.OpenWriteAsync("tex.png", CancellationToken.None))
                await stream.WriteAsync(TextureBytes, 0, TextureBytes.Length);

            var texture = new TextureResource { TextureResourceId = new TextureResourceId(-1) };
            texture.Sources.Add(new ResourceKey(ResourceUriType.LevelPath, "tex.png"));
            source.Textures.Add(texture.TextureResourceId, texture);

            var shape = new CompositeShape { ShapeId = new ShapeId(Guid.NewGuid()) };
            source.CompositeShapes.Add(shape.ShapeId, shape);

            var prefab = new Prefab { PrefabId = PrefabId.NewId() };
            var drawn = new ShapeObject
                { ObjectId = new ObjectId(1), ShapeId = shape.ShapeId, TextureResourceId = texture.TextureResourceId };
            prefab.Objects.Add(drawn.ObjectId, drawn);
            source.Prefabs.Add(prefab.PrefabId, prefab);

            // An unrelated theme stays behind: the closure is what the prefab reaches, not the whole source.
            var theme = new ThemeData { ThemeId = new ThemeId(Guid.NewGuid()) };
            source.Themes.Add(theme.ThemeId, theme);

            var collections = new CollectionsService(new CollectionSources(new List<ICollectionSource>()));
            var content = await collections.BuildSelection("my prefab", null, source, null, folder,
                new[] { ResourceRef.Of(prefab.PrefabId) });

            using var archive = new MemoryStream();
            await collections.PackArchive(content, archive, ArchiveFormat.Zip);
            archive.Position = 0;

            var (result, read) = await CollectionArchive.UnpackAsync(archive, new MemoryContentStore("read"),
                new SerializationService());

            Assert.AreEqual(CollectionArchiveResult.Ok, result);
            Assert.AreEqual(1, read.Resources.Prefabs.Count);
            Assert.AreEqual(1, read.Resources.CompositeShapes.Count);
            Assert.AreEqual(1, read.Resources.Textures.Count);
            Assert.AreEqual(0, read.Resources.Themes.Count);

            var media = CollectionWriter.MediaPathsOf(read).Single();
            Assert.IsTrue(await read.Store.ExistsAsync(media, CancellationToken.None), media);
        }
    }
}
