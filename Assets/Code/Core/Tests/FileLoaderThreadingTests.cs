using System;
using System.Collections;
using System.IO;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models.Data;
using BH.SDK.Models.Primitives;
using BH.SDK.Serialization;
using BH.SDK.Serialization.Serializers;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Core.Tests
{
    // Pins two things: the caller returns on the MAIN thread, and concurrent callers do not corrupt the
    // shared serializer (SerializerGate). The concurrency case is a smoke test; it asserts on content.
    public class FileLoaderThreadingTests
    {
        private const int ConcurrentLoads = 16;

        private DirectoryInfo _tempDirectory;
        private FileLoaderService _fileLoader;

        [SetUp]
        public void SetUp()
        {
            _tempDirectory = new DirectoryInfo(Path.Combine(Path.GetTempPath(),
                "BH_FileLoaderThreadingTests_" + Guid.NewGuid()));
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
        [Category(Metadata.Category.Normal)]
        public IEnumerator SaveEnvelope_ResumesOnTheMainThread() => ResumesOnMainThread().ToCoroutine();

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Hard)]
        public IEnumerator LoadEnvelope_Concurrently_EveryPayloadSurvives() => ConcurrentLoad().ToCoroutine();

        private async UniTask ResumesOnMainThread()
        {
            var mainThreadId = Thread.CurrentThread.ManagedThreadId;
            var theme = new ThemeData(ThemeId.NewGuid(), "Threading");

            await _fileLoader.SaveEnvelope(_tempDirectory, "theme", theme, SerializationType.Json);
            Assert.AreEqual(mainThreadId, Thread.CurrentThread.ManagedThreadId,
                "SaveEnvelope left the caller on a background thread.");

            await _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, "theme");
            Assert.AreEqual(mainThreadId, Thread.CurrentThread.ManagedThreadId,
                "LoadEnvelope left the caller on a background thread.");
        }

        private async UniTask ConcurrentLoad()
        {
            var written = new ThemeData[ConcurrentLoads];
            for (var i = 0; i < ConcurrentLoads; i++)
            {
                written[i] = new ThemeData(ThemeId.NewGuid(), "Theme " + i);
                await _fileLoader.SaveEnvelope(_tempDirectory, Name(i), written[i], SerializationType.Json);
            }

            var loads = new UniTask<(ThemeData Value, SerializationType Format)>[ConcurrentLoads];
            for (var i = 0; i < ConcurrentLoads; i++)
                loads[i] = _fileLoader.LoadEnvelope<ThemeData>(_tempDirectory, Name(i));

            var loaded = await UniTask.WhenAll(loads);

            for (var i = 0; i < ConcurrentLoads; i++)
                Assert.IsTrue(written[i].Equals(loaded[i].Value),
                    $"Payload {i} came back wrong after {ConcurrentLoads} concurrent loads.");
        }

        private static string Name(int index) => "theme_" + index;
    }
}
