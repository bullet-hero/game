using System;
using System.Collections;
using System.IO;
using BH.Core.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Values;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // FileLoaderService.LoadEnvelope/SaveEnvelope is the first app-level (Assets/Code) caller of
    // IDataSerializer.SerializeEnvelope/DeserializeEnvelope (previously only exercised by the SDK's
    // own SerializationTests.TestDataSerializerRoundTrip) - this round-trips through actual disk
    // files for both formats to make sure the Core-side wiring (path/extension resolution,
    // [DataVersion] reflection, byte file IO) is correct end to end.
    public class FileLoaderServiceEnvelopeTests
    {
        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(), "BH_FileLoaderServiceEnvelopeTests_" + Guid.NewGuid()));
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
        public IEnumerator SaveThenLoadEnvelope_RoundTrips_Json() => RoundTrip(SerializationType.Json).ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator SaveThenLoadEnvelope_RoundTrips_Bson() => RoundTrip(SerializationType.Bson).ToCoroutine();

        private async UniTask RoundTrip(SerializationType format)
        {
            var theme = new ThemeData(ThemeId.NewGuid(), "Test Theme");
            theme.Matrix[0] = new Color4Value(0.1f, 0.2f, 0.3f, 0.4f);

            await _fileLoader.SaveEnvelope(_tempDirectory, "theme", theme, format);

            var expectedFile = new FileInfo(Path.Combine(_tempDirectory.FullName, "theme" + format.ToFileExtension()));
            Assert.IsTrue(expectedFile.Exists);

            var (loaded, loadedFormat) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, "theme");

            Assert.AreEqual(format, loadedFormat);
            Assert.IsNotNull(loaded);
            Assert.IsTrue(theme.Equals(loaded));
        }
    }
}
