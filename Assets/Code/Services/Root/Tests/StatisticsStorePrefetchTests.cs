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
    // WHAT THESE PIN, AND WHAT THEY DO NOT. They pin the CONTRACT that PrefetchAsync reads the ids
    // as they were when it was asked, and keeps reading them however soon the caller reuses its
    // buffer. They do NOT reproduce the crash that prompted them, and saying so is the point of this
    // comment: a green test that is believed to guard something it does not is worse than no test.
    //
    // The crash was `Collection was modified` thrown out of this method's own foreach, into a
    // forgotten task, four times per level-browser open. The chain is not in doubt - the stack names
    // the loop, LevelsView.PrefetchProgress is the only caller and hands it the same List field on
    // every scan-progress tick (clear, refill, .Forget()), and the counts agree exactly: five levels
    // scanned, four clobbered prefetches.
    //
    // It cannot be reproduced from here because the window only exists while the method is SUSPENDED,
    // and nothing in an EditMode test suspends it: a level with no statistics file is answered by an
    // existence probe and never awaits, and a level WITH one is read through UnityWebRequest, which
    // completes inline for a local file under the editor's loop. So the loop runs to completion
    // inside the call and no mutation can interleave. Reproducing it faithfully needs a seam over
    // FileLoaderService that does not exist today; a timing-based approximation would be a flaky
    // test pretending to be a regression test.
    //
    // Both cases are [UnityTest] rather than an async void or a blocking wait: EditMode tests run on
    // the main thread, which is the only one Unity posts continuations to, so blocking on the task
    // here deadlocks the editor outright - see BH.SDK.Tests' AsyncAssert header, and
    // AsyncDisciplineTests, which reads these sources and bans the blocking forms outright.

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