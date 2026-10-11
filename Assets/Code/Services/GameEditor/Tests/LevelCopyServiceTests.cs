using System;
using System.Collections;
using System.IO;
using BH.Core;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Primitives.Resources;
using BH.SDK.Models.Resources;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.Services.GameEditor.Services;
using BH.Services.Root.Services;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Services.GameEditor.Tests
{
    // A copy must not keep the original's LevelId, or its runs would be filed into the original's stats file.
    public class LevelCopyServiceTests
    {
        private DirectoryInfo _sourceFolder;
        private ResourceSettings _resourceSettings;
        private ResourceManager _resourceManager;
        private LevelCopyService _service;
        private LevelMetaInfo _source;
        private bool _ignoredMessages;

        private static readonly LevelId SourceId = new(Guid.Parse("aaaaaaaa-bbbb-cccc-dddd-eeeeeeeeeeee"));

        private sealed class NoProgress : ILoadingProgress
        {
            private sealed class Session : IDisposable
            {
                public void Dispose()
                {
                }
            }

            public IDisposable Begin(LoadingStage stage) => new Session();

            public void Report(LoadingStage stage)
            {
            }

            public void ReportProgress(float normalized)
            {
            }
        }

        [SetUp]
        public void SetUp()
        {
            // Loading a logo that was never written logs; the flag is global, so it is put back.
            _ignoredMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;

            _sourceFolder = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_LevelCopy_" + Guid.NewGuid()));
            _sourceFolder.Create();

            _resourceSettings = ScriptableObject.CreateInstance<ResourceSettings>();
            _resourceManager = new ResourceManager(_resourceSettings, new GeneralSettings());

            var fileLoader = new FileLoaderService(new SerializationService());
            var levelLoader = new LevelLoaderService(fileLoader, _resourceManager, new NoProgress());

            _service = new LevelCopyService(levelLoader, new LocalizationService(),
                new LevelsCache(levelLoader), new GeneralSettings(), new FakeLocalizedText());
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = _ignoredMessages;

            _resourceManager.Dispose();
            UnityEngine.Object.DestroyImmediate(_resourceSettings);

            if (_sourceFolder.Exists) _sourceFolder.Delete(recursive: true);

            if (_source.IsValid() && _source.Meta != null)
            {
                // The copy is written into persistentData like a real one, so it is removed here.
                foreach (var folder in PathUtils.GetLevelDirectoryInfo().EnumerateDirectories())
                    if (folder.CreationTimeUtc > DateTime.UtcNow.AddMinutes(-5)
                        && folder.Name != SourceId.value.ToString()
                        && File.Exists(Path.Combine(folder.FullName, "cover.png")))
                        folder.Delete(recursive: true);
            }
        }

        private async UniTask WriteSourceLevel()
        {
            var fileLoader = new FileLoaderService(new SerializationService());

            var meta = new LevelMeta
            {
                LevelId = SourceId,
                LevelName = new StringValue { Value = "Volcano" },
            };

            var level = new Level();
            var textureId = new TextureResourceId(1);
            level.Resources.Textures.Add(textureId,
                new TextureResource(textureId, new System.Collections.Generic.List<ResourceKey>
                {
                    new(SDK.Models.Enums.Resources.ResourceUriType.LevelPath, "cover.png"),
                }));

            await fileLoader.SaveEnvelope(_sourceFolder, FileNames.MetadataFileBaseName, meta,
                SerializationType.Json);
            await fileLoader.SaveEnvelope(_sourceFolder, FileNames.LevelFileBaseName, level,
                SerializationType.Json);
            File.WriteAllBytes(Path.Combine(_sourceFolder.FullName, "cover.png"),
                new byte[] { 9, 8, 7, 6, 5 });

            // Addressed rather than folder-backed, exactly as a builtin level arrives.
            _source = new LevelMetaInfo(_sourceFolder.FullName, meta, null, default);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Copy_MintsANewId_AndCarriesTheFilesTheModelNames()
            => CopyOnce().ToCoroutine();

        private async UniTask CopyOnce()
        {
            await WriteSourceLevel();

            var copy = await _service.CopyAsync(_source, default);

            Assert.IsTrue(copy.IsValid(), "the copy must be readable");
            Assert.AreNotEqual(SourceId, copy.MetaInfo.Meta.LevelId,
                "sharing the id would point both levels at one statistics file");
            Assert.IsNotNull(copy.MetaInfo.LevelDirectory, "a copy is an ordinary, editable level");

            var carried = Path.Combine(copy.MetaInfo.LevelDirectory.FullName, "cover.png");
            Assert.IsTrue(File.Exists(carried), "a resource the model names is carried across");
            Assert.AreEqual(new byte[] { 9, 8, 7, 6, 5 }, File.ReadAllBytes(carried));

            // The documents are the caller's to write - either through EditorService (Copy and open)
            // or through WriteDocumentsAsync (Copy only), never copied from the source.
            Assert.IsFalse(File.Exists(Path.Combine(copy.MetaInfo.LevelDirectory.FullName,
                "level.json")), "the level document is written from the model, not copied");

            copy.MetaInfo.LevelDirectory.Delete(recursive: true);
        }

        // A name is suffixed so the copy is tellable apart in a list. The fake resolves nothing, so
        // this pins the fallback template rather than the shipped English one.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator Copy_NamesTheCopyApartFromTheOriginal() => CopyNames().ToCoroutine();

        private async UniTask CopyNames()
        {
            await WriteSourceLevel();

            var copy = await _service.CopyAsync(_source, default);
            var name = (StringValue)copy.MetaInfo.Meta.LevelName;

            Assert.AreNotEqual("Volcano", name.Value);
            Assert.IsTrue(name.Value.StartsWith("Volcano"), "the original name is still readable in it");

            copy.MetaInfo.LevelDirectory.Delete(recursive: true);
        }

        // The open level is copied from MEMORY (as the Dangerous Zone does) and the model handed in is left
        // untouched.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator CopyOfAnOpenLevel_ReadsTheModelInMemory_AndClonesIt()
            => CopyInMemory().ToCoroutine();

        private async UniTask CopyInMemory()
        {
            await WriteSourceLevel();

            // A resource the file on disk does not name at all: carrying it proves the copy was made
            // from THIS model rather than from a re-read of the level document.
            File.WriteAllBytes(Path.Combine(_sourceFolder.FullName, "unsaved.png"), new byte[] { 1, 2, 3 });

            var open = new Level();
            var textureId = new TextureResourceId(7);
            open.Resources.Textures.Add(textureId,
                new TextureResource(textureId, new System.Collections.Generic.List<ResourceKey>
                {
                    new(SDK.Models.Enums.Resources.ResourceUriType.LevelPath, "unsaved.png"),
                }));

            var copy = await _service.CopyAsync(_source, open, default);

            Assert.IsTrue(copy.IsValid(), "the copy must be readable");
            Assert.AreNotSame(open, copy.Level,
                "the copy is edited from now on, so it may not be the model the editor still holds");
            Assert.AreNotEqual(SourceId, copy.MetaInfo.Meta.LevelId);

            var carried = Path.Combine(copy.MetaInfo.LevelDirectory.FullName, "unsaved.png");
            Assert.IsTrue(File.Exists(carried), "the files the OPEN model names are the ones copied");
            Assert.AreEqual(new byte[] { 1, 2, 3 }, File.ReadAllBytes(carried));

            Assert.AreEqual(1, open.Resources.Textures.Count, "the model handed in is not written to");

            copy.MetaInfo.LevelDirectory.Delete(recursive: true);
        }

        // ai/ is in no model, so a folder source is listed for it; files breaking AiFolderRules stay behind.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator CopyOfAFolderLevel_CarriesTheAiContext() => CopyAiContext().ToCoroutine();

        private async UniTask CopyAiContext()
        {
            await WriteSourceLevel();

            var ai = _sourceFolder.CreateSubdirectory(FileNames.AiDirectory);
            File.WriteAllText(Path.Combine(ai.FullName, FileNames.AiContextFile), "# Brief\nA volcano.\n");
            File.WriteAllText(Path.Combine(ai.FullName, FileNames.AiManifestFile),
                "{ \"format\": 1, \"share\": true }");
            File.WriteAllText(Path.Combine(ai.FullName, "script.py"), "print()");
            ai.CreateSubdirectory("sub");
            File.WriteAllText(Path.Combine(ai.FullName, "sub", "notes.md"), "nested");

            var copy = await _service.CopyAsync(_source, default);

            Assert.IsTrue(copy.IsValid(), "the copy must be readable");

            var copied = Path.Combine(copy.MetaInfo.LevelDirectory.FullName, FileNames.AiDirectory);
            Assert.AreEqual("# Brief\nA volcano.\n",
                File.ReadAllText(Path.Combine(copied, FileNames.AiContextFile)));
            Assert.IsTrue(File.Exists(Path.Combine(copied, FileNames.AiManifestFile)));
            Assert.IsFalse(File.Exists(Path.Combine(copied, "script.py")), "only .md and .json travel");
            Assert.IsFalse(Directory.Exists(Path.Combine(copied, "sub")), "ai/ has no subfolders");

            copy.MetaInfo.LevelDirectory.Delete(recursive: true);
        }
    }
}