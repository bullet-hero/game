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
    // SERIALIZATION MOVED OFF THE MAIN THREAD so a loading screen could animate through it, and these
    // pin the two things that move could break rather than the round trip itself (which
    // `FileLoaderServiceEnvelopeTests` beside this file already covers end to end):
    //
    // - the caller must come back on the MAIN thread, since everything downstream of a load touches
    //   Unity objects - NativeCollections, registries, the visual tree;
    // - CONCURRENT callers must not corrupt each other. `SerializationService.GetDataSerializer`
    //   caches one `IDataSerializer` per format and each wraps a single shared `JsonSerializer`, which
    //   is not thread-safe; the semaphore inside `FileLoaderService` is what makes that safe, and the
    //   four library services plus `RegistryManager` genuinely do load in batches.
    //
    // The concurrency case is a smoke test by nature - without the lock it fails intermittently rather
    // than always - so it round-trips enough distinct payloads that a shared-state failure has room to
    // show, and asserts on content rather than on not throwing.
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
