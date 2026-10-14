using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Utils;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UniRx;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    /// <summary> <see cref="AvatarSkinService"/> on a temp folder: what is worn at launch, that a skin is
    /// found by its id, what a save creates, what an import refuses, and that only the worn skin's meshes
    /// stay registered. </summary>
    public class AvatarSkinServiceTests
    {
        private static readonly SerializationService Serialization = new();

        private string _root;
        private FakeMeshes _meshes;
        private AvatarSkinService _service;

        private sealed class FakeMeshes : IAvatarSkinMeshes
        {
            public readonly HashSet<ShapeId> Live = new();

            public void Add(CompositeShape shape) => Live.Add(shape.ShapeId);

            public void Remove(ShapeId shapeId) => Live.Remove(shapeId);
        }

        [SetUp]
        public void SetUp()
        {
            _root = Path.Combine(Path.GetTempPath(), "bh-skins-" + Guid.NewGuid().ToString("N"));
            _meshes = new FakeMeshes();
            _service = new AvatarSkinService(Serialization, new FileLoaderService(Serialization),
                new BusyGateService(), _meshes, Path.Combine(_root, "skins"));
        }

        [TearDown]
        public void TearDown()
        {
            _service.Dispose();
            if (Directory.Exists(_root)) Directory.Delete(_root, true);
        }

        private string SkinsDir => Path.Combine(_root, "skins");

        private void WriteFile(string name, object value)
        {
            Directory.CreateDirectory(SkinsDir);
            File.WriteAllText(Path.Combine(SkinsDir, name), Serialization.SerializeData(value));
        }

        private static string FileOf(AvatarSkin skin) => AvatarSkinFiles.FileNameOf(skin.Id);

        private static AvatarSkin Holed()
        {
            var skin = new AvatarSkin { Id = AvatarSkinId.NewId(), Name = "holed", Columns = 3, Rows = 3 };
            skin.Mask = AvatarSkinMask.Full(3, 3) & ~AvatarSkinMask.Bit(1, 1);
            return skin;
        }

        private static AvatarSkin WithTriangle()
        {
            var mesh = ShapeId.NewId();
            var skin = new AvatarSkin { Id = AvatarSkinId.NewId(), Name = "tri" };
            skin.Parts[0] = new AvatarSkinPart(mesh, 0);
            skin.Meshes.Add(new AvatarSkinShape(mesh,
                new List<Vector2Value> { new(-0.5f, -0.5f), new(0.5f, -0.5f), new(0f, 0.5f) },
                new List<int> { 0, 1, 2 }));
            return skin;
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator NoFolder_WearsTheClassicSkin() => UniTask.ToCoroutine(async () =>
        {
            await _service.LoadActive();

            Assert.AreEqual(AvatarSkinId.Classic, _service.CurrentId);
            Assert.AreEqual(25, _service.Current.FilledCount);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ASelectedFile_IsWorn() => UniTask.ToCoroutine(async () =>
        {
            var holed = Holed();
            WriteFile(FileOf(holed), holed);
            WriteFile("selection.json", new AvatarSkinSelection(holed.Id));

            await _service.LoadActive();

            Assert.AreEqual(holed.Id, _service.CurrentId);
            Assert.AreEqual(8, _service.Current.FilledCount);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator AFileUnderAnotherName_IsFoundByItsId() => UniTask.ToCoroutine(async () =>
        {
            var holed = Holed();
            WriteFile("my cool skin.json", holed);
            WriteFile("selection.json", new AvatarSkinSelection(holed.Id));

            await _service.LoadActive();
            Assert.AreEqual(holed.Id, _service.CurrentId);

            var edited = _service.CurrentModel.Copy();
            edited.Size = 0.8f;
            Assert.IsTrue(await _service.SaveActive(edited));
            Assert.IsFalse(File.Exists(Path.Combine(SkinsDir, FileOf(holed))), "a save writes where the skin is");
            var saved = Serialization.DeserializeData<AvatarSkin>(
                File.ReadAllText(Path.Combine(SkinsDir, "my cool skin.json")));
            Assert.AreEqual(0.8f, saved.Size);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator TheScan_ReportsATwinIdAndAMissingOne() => UniTask.ToCoroutine(async () =>
        {
            var holed = Holed();
            WriteFile("a.json", holed);
            WriteFile("b.json", holed);
            var noId = Holed();
            noId.Id = AvatarSkinId.Null;
            WriteFile("c.json", noId);

            var entries = await _service.ScanLibrary();

            Assert.AreEqual(3, entries.Count);
            Assert.IsNull(entries[0].Error);
            Assert.AreEqual(holed.Id, entries[0].Id);
            Assert.IsNotNull(entries[1].Error, "the second file with one id is not a second skin");
            Assert.IsNotNull(entries[2].Error);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator ABrokenOrMissingSelection_WearsClassicAndKeepsTheFile() => UniTask.ToCoroutine(async () =>
        {
            var broken = Holed();
            broken.Mask = AvatarSkinMask.Bit(0, 0);
            WriteFile(FileOf(broken), broken);
            WriteFile("selection.json", new AvatarSkinSelection(broken.Id));
            var before = File.ReadAllText(Path.Combine(SkinsDir, "selection.json"));

            await _service.LoadActive();

            Assert.AreEqual(AvatarSkinId.Classic, _service.CurrentId);
            Assert.AreEqual(before, File.ReadAllText(Path.Combine(SkinsDir, "selection.json")));

            WriteFile("selection.json", new AvatarSkinSelection(AvatarSkinId.NewId()));
            await _service.LoadActive();
            Assert.AreEqual(AvatarSkinId.Classic, _service.CurrentId);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SavingOverClassic_CreatesASkinWithAFreshIdAndSelectsIt() => UniTask.ToCoroutine(async () =>
        {
            await _service.LoadActive();

            Assert.IsTrue(await _service.SaveActive(Holed()));
            var first = _service.CurrentId;
            Assert.IsFalse(first.IsBuiltin());
            Assert.IsTrue(File.Exists(Path.Combine(SkinsDir, AvatarSkinFiles.FileNameOf(first))));
            var selection = Serialization.DeserializeData<AvatarSkinSelection>(
                File.ReadAllText(Path.Combine(SkinsDir, "selection.json")));
            Assert.AreEqual(first, selection.Skin);
            Assert.AreEqual(AvatarSkinService.FirstSkinName, _service.CurrentModel.Name);

            Assert.IsTrue(await _service.Select(AvatarSkinId.Classic));
            Assert.IsTrue(await _service.SaveActive(Holed()));
            Assert.AreNotEqual(first, _service.CurrentId);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator AnImport_IsRefusedWhenBroken_AndTakesAFreshIdWhenItsOwnIsTaken() =>
            UniTask.ToCoroutine(async () =>
            {
                Directory.CreateDirectory(_root);
                var picked = Path.Combine(_root, "picked.json");
                var broken = Holed();
                broken.Mask = AvatarSkinMask.Bit(0, 0);
                File.WriteAllText(picked, Serialization.SerializeData(broken));

                Assert.IsNull(await _service.Import(picked));

                var holed = Holed();
                File.WriteAllText(picked, Serialization.SerializeData(holed));
                Assert.AreEqual(holed.Id, await _service.Import(picked));
                Assert.IsTrue(File.Exists(Path.Combine(SkinsDir, FileOf(holed))));

                var again = await _service.Import(picked);
                Assert.IsTrue(again.HasValue);
                Assert.AreNotEqual(holed.Id, again.Value, "a second import of one skin is a second skin");

                var noId = Holed();
                noId.Id = AvatarSkinId.Null;
                File.WriteAllText(picked, Serialization.SerializeData(noId));
                Assert.IsTrue((await _service.Import(picked)).Value.IsEnabled(), "a hand-written file gets an id");
            });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Create_WritesANumberedSkinAndWearsIt() => UniTask.ToCoroutine(async () =>
        {
            await _service.LoadActive();

            var first = await _service.Create(Holed().Copy());
            var holed = Holed();
            holed.Name = null;
            var second = await _service.Create(holed);

            Assert.AreEqual(second, _service.CurrentId, "a created skin is worn");
            Assert.AreNotEqual(first, second);
            var library = await _service.ScanLibrary();
            Assert.AreEqual("holed", library.Single(entry => entry.Id == first).DisplayName, "a given name is kept");
            Assert.AreEqual(AvatarSkinService.FirstSkinName + " 2", _service.CurrentModel.Name);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator DeleteFile_RemovesABrokenFile_ButNeverTheWornOne() => UniTask.ToCoroutine(async () =>
        {
            var holed = Holed();
            WriteFile(FileOf(holed), holed);
            Directory.CreateDirectory(SkinsDir);
            var broken = Path.Combine(SkinsDir, "broken.json");
            File.WriteAllText(broken, "{ not a skin");
            Assert.IsTrue(await _service.Select(holed.Id));

            Assert.IsTrue(await _service.DeleteFile(broken));
            Assert.IsFalse(File.Exists(broken));
            Assert.IsFalse(await _service.DeleteFile(Path.Combine(SkinsDir, FileOf(holed))), "the worn one stays");
            Assert.IsFalse(await _service.DeleteFile(Path.Combine(_root, "elsewhere.json")), "outside skins/");
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator Select_RaisesChanged() => UniTask.ToCoroutine(async () =>
        {
            var holed = Holed();
            WriteFile(FileOf(holed), holed);
            var raised = 0;
            using var subscription = _service.Changed.Subscribe(_ => raised++);

            Assert.IsTrue(await _service.Select(holed.Id));

            Assert.AreEqual(1, raised);
            Assert.IsFalse(await _service.Select(AvatarSkinId.NewId()), "a skin that cannot be worn is not selected");
            Assert.AreEqual(1, raised);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SwitchingSkins_UnregistersTheLastOnesMeshes() => UniTask.ToCoroutine(async () =>
        {
            var tri = WithTriangle();
            var holed = Holed();
            WriteFile(FileOf(tri), tri);
            WriteFile(FileOf(holed), holed);

            Assert.IsTrue(await _service.Select(tri.Id));
            Assert.AreEqual(1, _meshes.Live.Count);
            Assert.AreEqual(_service.Current.parts[0].shape, new List<ShapeId>(_meshes.Live)[0]);
            Assert.AreNotEqual(tri.Meshes[0].Id, _service.Current.parts[0].shape, "worn under a fresh id");

            Assert.IsTrue(await _service.Select(holed.Id));
            Assert.AreEqual(0, _meshes.Live.Count);
        });
    }
}
