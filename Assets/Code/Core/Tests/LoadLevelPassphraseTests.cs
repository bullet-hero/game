using System;
using System.Collections;
using System.IO;
using BH.Core.Models;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // The game's own load of a protected level: it must use the passphrase the menu cached.
    public class LoadLevelPassphraseTests
    {
        private static readonly char[] Passphrase = "пароль уровня".ToCharArray();

        private DirectoryInfo _tempDirectory;
        private LevelLoaderService _levelLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_LoadLevelPassphraseTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
            _levelLoader = new LevelLoaderService(new FileLoaderService(new SerializationService()), null,
                NullLoadingProgress.Instance);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        private async UniTask<LevelMetaInfo> WriteProtectedLevel()
        {
            await _levelLoader.SaveLevelProtected(_tempDirectory, new Level(), SerializationType.Json, Passphrase);
            return new LevelMetaInfo(_tempDirectory, new LevelMeta(), levelProtected: true);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadLevel_WithThePassphrase_ReadsAProtectedLevel() => UniTask.ToCoroutine(async () =>
        {
            var info = await WriteProtectedLevel();
            var (level, _) = await _levelLoader.LoadLevel(info, default, passphrase: Passphrase);

            Assert.IsNotNull(level);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadLevel_WithoutAPassphrase_ReadsNothing() => UniTask.ToCoroutine(async () =>
        {
            var info = await WriteProtectedLevel();
            var (level, _) = await _levelLoader.LoadLevel(info, default);

            Assert.IsNull(level);
        });
    }
}
