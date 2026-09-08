using System;
using System.Collections;
using System.IO;
using System.Threading;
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
    // [ModelGeneration] reflection, byte file IO) is correct end to end.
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
        public IEnumerator SaveThenLoadEnvelope_RoundTrips_Blob() => RoundTrip(SerializationType.Blob).ToCoroutine();

        // The failure this pins is silent and permanent: FindDataFile prefers .json unconditionally,
        // so a level converted to Blob used to keep loading the level.json left behind - every edit
        // after the conversion written to a file nothing read.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveEnvelope_RemovesTheOtherFormatsFile() => ConvertFormat().ToCoroutine();

        private async UniTask ConvertFormat()
        {
            var theme = new ThemeData(ThemeId.NewGuid(), "Test Theme");

            await _fileLoader.SaveEnvelope(_tempDirectory, "theme", theme, SerializationType.Json);
            await _fileLoader.SaveEnvelope(_tempDirectory, "theme", theme, SerializationType.Blob);

            var jsonFile = new FileInfo(Path.Combine(_tempDirectory.FullName, "theme.json"));
            var blobFile = new FileInfo(Path.Combine(_tempDirectory.FullName, "theme.blob"));
            Assert.IsFalse(jsonFile.Exists, "Stale .json survived the conversion");
            Assert.IsTrue(blobFile.Exists);

            var (loaded, loadedFormat) = await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, "theme");
            Assert.AreEqual(SerializationType.Blob, loadedFormat);
            Assert.IsTrue(theme.Equals(loaded));
        }

        // Cancelling the level browser (closing the screen) cancels the fetch mid-scan, and a
        // cancellation is not a load failure: swallowing it logged an error per remaining level and
        // let the scan keep walking the folder after the caller had already gone away.
        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator LoadEnvelope_PropagatesCancellation() => Cancellation().ToCoroutine();

        private async UniTask Cancellation()
        {
            var theme = new ThemeData(ThemeId.NewGuid(), "Test Theme");
            await _fileLoader.SaveEnvelope(_tempDirectory, "theme", theme, SerializationType.Json);

            using var source = new CancellationTokenSource();
            source.Cancel();

            var canceled = false;
            try
            {
                await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, "theme", source.Token);
            }
            catch (OperationCanceledException)
            {
                canceled = true;
            }

            Assert.IsTrue(canceled, "Cancellation was swallowed and reported as a load failure");
        }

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
