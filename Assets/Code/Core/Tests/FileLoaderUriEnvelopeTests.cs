using System;
using System.Collections;
using System.IO;
using BH.Core.Services;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // The read path a builtin level takes: no DirectoryInfo, no extension probe, the format stated
    // up front. Exercised against a real file through the real request stack, since the parts that
    // can break here are exactly the ones a pure test would stub out.
    public class FileLoaderUriEnvelopeTests
    {
        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_FileLoaderUriEnvelopeTests_" + Guid.NewGuid()));
            _tempDirectory.Create();
            _fileLoader = new FileLoaderService(new SerializationService());
        }

        [TearDown]
        public void TearDown()
        {
            if (_tempDirectory.Exists)
                _tempDirectory.Delete(recursive: true);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadEnvelopeUri_Json_ReadsWhatSaveEnvelopeWrote()
            => ReadThroughUri(SerializationType.Json).ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadEnvelopeUri_Bson_ReadsWhatSaveEnvelopeWrote()
            => ReadThroughUri(SerializationType.Bson).ToCoroutine();

        private async UniTask ReadThroughUri(SerializationType format)
        {
            var meta = new LevelMeta
            {
                LevelId = LevelId.NewId(),
                LevelName = new StringValue { Value = "Volcano" },
            };
            await _fileLoader.SaveEnvelope(_tempDirectory, FileNames.MetadataFileBaseName, meta, format);

            var loaded = await _fileLoader.LoadEnvelopeUri<LevelMeta>(_tempDirectory.FullName,
                FileNames.MetadataFileBaseName, format);

            Assert.IsNotNull(loaded);
            Assert.AreEqual(meta.LevelId, loaded.LevelId);
        }

        // The format is an input here, so naming the wrong one names a file that is not there. That
        // is a missing level, not an exception - the same answer LoadEnvelope gives for a folder
        // with nothing in it.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadEnvelopeUri_MissingFile_ReturnsDefault() => MissingFile().ToCoroutine();

        private async UniTask MissingFile()
        {
            var loaded = await _fileLoader.LoadEnvelopeUri<LevelMeta>(_tempDirectory.FullName,
                FileNames.MetadataFileBaseName, SerializationType.Json);
            Assert.IsNull(loaded);
        }
    }
}
