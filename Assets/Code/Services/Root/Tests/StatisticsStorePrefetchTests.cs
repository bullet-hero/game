using System.Collections;
using System.Collections.Generic;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models.Primitives;
using BH.SDK.Models.Statistics;
using BH.SDK.Serialization;
using BH.Services.Root.Services;
using Cysharp.Threading.Tasks;
using NUnit.Framework;
using UnityEngine.TestTools;

namespace BH.Services.Root.Tests
{
    // Pins the snapshot contract of PrefetchAsync, NOT the original crash:
    // Docs/TESTING-LOCKS.md (Async EditMode tests).

    /// <summary> PrefetchAsync takes a snapshot of the ids it is handed, so a caller reusing its
    /// buffer on the next tick cannot clobber a prefetch already in flight. </summary>
    public class StatisticsStorePrefetchTests
    {
        private LevelId _withFile;
        private LevelId _withoutFile;

        [SetUp]
        public void SetUp()
        {
            _withFile = LevelId.NewId();
            _withoutFile = LevelId.NewId();

            var loader = CreateLoader();
            loader.SaveBlocking(BasePathType.PersistentData,
                PathUtils.GetLevelStatisticsFilePath(_withFile), new LevelStatistics(_withFile));

            Assert.IsTrue(PathUtils.GetLevelStatisticsFile(_withFile).Exists,
                "the fixture needs a level whose file is actually read, or nothing ever awaits");
            Assert.IsFalse(PathUtils.GetLevelStatisticsFile(_withoutFile).Exists);
        }

        [TearDown]
        public void TearDown()
        {
            Delete(_withFile);
            Delete(_withoutFile);
        }

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator PrefetchAsync_SurvivesTheCallerClearingTheListItWasHanded()
            => SurvivesClearing().ToCoroutine();

        private async UniTask SurvivesClearing()
        {
            var store = new StatisticsStore(CreateLoader());
            var ids = new List<LevelId> { _withFile, _withoutFile };

            // Not awaited yet: the call runs synchronously until the first read suspends it, which
            // is the first id. Clearing here is exactly what the browser's next progress tick does.
            var prefetch = store.PrefetchAsync(ids);
            ids.Clear();

            // The await IS the assertion - an InvalidOperationException out of the enumeration
            // surfaces here and fails the test with its own stack.
            await prefetch;
        }

        // The snapshot must not cost the caller anything either: whatever was in the list WHEN the
        // call was made still gets read, however soon the caller reuses its buffer afterwards.

        [UnityTest]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public IEnumerator PrefetchAsync_StillReadsEverythingTheListHeldAtTheCall()
            => ReadsEverything().ToCoroutine();

        private async UniTask ReadsEverything()
        {
            var store = new StatisticsStore(CreateLoader());
            var ids = new List<LevelId> { _withFile, _withoutFile };

            var prefetch = store.PrefetchAsync(ids);
            ids.Clear();
            await prefetch;

            Assert.IsTrue(store.TryGet(_withFile, out _), "the read id was dropped");
            Assert.IsTrue(store.TryGet(_withoutFile, out _),
                "the id after the suspension point was dropped");
        }

        private static FileLoaderService CreateLoader() => new(new SerializationService());

        private static void Delete(LevelId levelId)
        {
            var file = PathUtils.GetLevelStatisticsFile(levelId);
            if (file.Exists) file.Delete();
        }
    }
}