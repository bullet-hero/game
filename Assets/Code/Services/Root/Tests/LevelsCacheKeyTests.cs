using System;
using System.Collections;
using System.IO;
using BH.Core;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.Services.Root.Services;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    // The cache keys on the level's resolved BASE, which is what a level with no folder can answer
    // too. Two things ride on that key and neither had a test: a level reachable through two sources
    // must be listed once, and a level with no directory must survive the whole registration.
    public class LevelsCacheKeyTests
    {
        private DirectoryInfo _tempDirectory;
        private ResourceSettings _resourceSettings;
        private ResourceManager _resourceManager;
        private LevelsCache _cache;

        private sealed class NoProgress : ILoadingProgress
        {
            private sealed class Session : IDisposable
            {
                public void Dispose() { }
            }

            public IDisposable Begin(LoadingStage stage) => new Session();
            public void Report(LoadingStage stage) { }
            public void ReportProgress(float normalized) { }
        }

        // The levels written here have no logo.png, so loading one logs. The flag is global, so it
        // is put back in TearDown rather than left on for whatever runs next.
        private bool _ignoredMessages;

        [SetUp]
        public void SetUp()
        {
            _ignoredMessages = LogAssert.ignoreFailingMessages;
            LogAssert.ignoreFailingMessages = true;

            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_LevelsCacheKeyTests_" + Guid.NewGuid()));
            _tempDirectory.Create();

            _resourceSettings = ScriptableObject.CreateInstance<ResourceSettings>();
            _resourceManager = new ResourceManager(_resourceSettings, new GeneralSettings());
            var fileLoader = new FileLoaderService(new SerializationService());
            _cache = new LevelsCache(new LevelLoaderService(fileLoader, _resourceManager, new NoProgress()));
        }

        [TearDown]
        public void TearDown()
        {
            LogAssert.ignoreFailingMessages = _ignoredMessages;
            _cache.Dispose();
            _resourceManager.Dispose();
            UnityEngine.Object.DestroyImmediate(_resourceSettings);
            if (_tempDirectory.Exists) _tempDirectory.Delete(recursive: true);
        }

        private async UniTask WriteMeta()
        {
            var fileLoader = new FileLoaderService(new SerializationService());
            await fileLoader.SaveEnvelope(_tempDirectory, FileNames.MetadataFileBaseName,
                new LevelMeta(), SerializationType.Json);
        }

        // One folder, two configured sources. It used to be loaded once and LISTED TWICE, because a
        // cache hit fell through to the same _list.Add a miss did.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RegisterLoad_SameFolderTwoSources_ListsItOnce() => SameFolder().ToCoroutine();

        private async UniTask SameFolder()
        {
            await WriteMeta();

            var location = LevelLocation.OfDirectory(_tempDirectory);
            await _cache.RegisterLoad(location, "local");
            var second = await _cache.RegisterLoad(location, "workshop");

            Assert.AreEqual(1, _cache.List.Count);
            Assert.AreEqual("local", _cache.SourceOf(second), "the source that offered it first wins");
        }

        // A level with no DirectoryInfo at all: read through its base, keyed by it, and still
        // answerable by SourceOf - which used to go through LevelDirectory.FullName.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator RegisterLoad_LevelWithoutFolder_IsListedAndAttributed()
            => Folderless().ToCoroutine();

        private async UniTask Folderless()
        {
            await WriteMeta();

            var location = LevelLocation.OfUri(_tempDirectory.FullName,
                SerializationType.Json, SerializationType.Json);
            var info = await _cache.RegisterLoad(location, "builtin");

            Assert.IsTrue(info.IsValid(), "a level with no folder is still a level");
            Assert.IsNull(info.LevelDirectory, "and it must stay folderless - the editor reads that");
            Assert.AreEqual(1, _cache.List.Count);
            Assert.AreEqual("builtin", _cache.SourceOf(info));
        }
    }
}
