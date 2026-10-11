using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using BH.Core.Models;
using BH.Core.Models.Levels;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // The scan's answer per combination of the two documents. loadLogo is off: that path reads no
    // ResourceManager and reports no progress, so both are null here.
    public class LoadMetaInfoMissingTests
    {
        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;
        private LevelLoaderService _levelLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_LoadMetaInfoMissingTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
            _fileLoader = new FileLoaderService(new SerializationService());
            _levelLoader = new LevelLoaderService(_fileLoader, null, null);
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        private UniTask WriteLevel() =>
            _fileLoader.SaveEnvelope(_tempDirectory, FileNames.LevelFileBaseName, new Level(), SerializationType.Json);

        private UniTask WriteMeta() =>
            _fileLoader.SaveEnvelope(_tempDirectory, FileNames.MetadataFileBaseName, new LevelMeta(),
                SerializationType.Json);

        private UniTask<LevelMetaInfo> Scan() =>
            _levelLoader.LoadMetaInfo(LevelLocation.OfDirectory(_tempDirectory), default, loadLogo: false);

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LevelOnly_IsAMetaMissingStub() => UniTask.ToCoroutine(async () =>
        {
            await WriteLevel();
            var info = await Scan();

            Assert.IsTrue(info.IsValid());
            Assert.IsTrue(info.MetaMissing);
            Assert.IsFalse(info.LevelMissing);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LevelAndUnreadableMetadata_IsAMetaMissingStub() => UniTask.ToCoroutine(async () =>
        {
            await WriteLevel();
            File.WriteAllText(Path.Combine(_tempDirectory.FullName, "metadata.json"), "not json");

            // The unreadable file is logged as an error by the read; that log is the expected path here.
            LogAssert.Expect(LogType.Error, new Regex("Exception while loading envelope"));
            var info = await Scan();

            Assert.IsTrue(info.IsValid());
            Assert.IsTrue(info.MetaMissing);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator MetadataOnly_IsListedWithLevelMissing() => UniTask.ToCoroutine(async () =>
        {
            await WriteMeta();
            var info = await Scan();

            Assert.IsTrue(info.IsValid());
            Assert.IsTrue(info.LevelMissing);
            Assert.IsFalse(info.MetaMissing);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator EncryptedLevelOnly_IsAProtectedStub() => UniTask.ToCoroutine(async () =>
        {
            File.WriteAllBytes(Path.Combine(_tempDirectory.FullName, "level.json.gpg"), new byte[] { 1, 2, 3 });
            var info = await Scan();

            Assert.IsTrue(info.MetaMissing);
            Assert.IsTrue(info.LevelProtected);
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator NeitherDocument_IsNotALevel() => UniTask.ToCoroutine(async () =>
        {
            var info = await Scan();
            Assert.IsFalse(info.IsValid());
        });

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator BothDocuments_SetNeitherFlag() => UniTask.ToCoroutine(async () =>
        {
            await WriteLevel();
            await WriteMeta();
            var info = await Scan();

            Assert.IsTrue(info.IsValid());
            Assert.IsFalse(info.MetaMissing);
            Assert.IsFalse(info.LevelMissing);
        });
    }
}
