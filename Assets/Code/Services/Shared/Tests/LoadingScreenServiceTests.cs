using System.Collections.Generic;
using BH.Services.Shared.Progress;
using BH.Shared.Progress;
using NUnit.Framework;
using UniRx;

namespace BH.Services.Shared.Tests
{
    // What is worth pinning here is the NESTING, because it is what makes the loading screen usable at
    // all: one player-visible load is several nested sessions in code (`ScopeManager` opens the outer
    // one, `LevelLoaderService` opens `Reading` and `Validating` inside it), and a service that ended
    // the screen at the first inner Dispose would take it away half a second into a five-second load.
    //
    // The second half is the screen-swap pair, which is the one session that is NOT lexical - opened by
    // `ScopeManager.Load` and closed by the incoming screen's entry point, with every view in between
    // destroyed and rebuilt. Its test is the "a new screen reads the state back" case below.
    [TestFixture]
    public class LoadingScreenServiceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Begin_ActivatesAndNamesTheStage()
        {
            using var service = new LoadingScreenService();

            Assert.IsFalse(service.IsActive);
            Assert.AreEqual(LoadingStage.None, service.Stage);

            using (service.Begin(LoadingStage.Reading))
            {
                Assert.IsTrue(service.IsActive);
                Assert.AreEqual(LoadingStage.Reading, service.Stage);
            }

            Assert.IsFalse(service.IsActive);
            Assert.AreEqual(LoadingStage.None, service.Stage);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Begin_Nested_StaysActiveUntilTheOuterOneCloses()
        {
            using var service = new LoadingScreenService();

            var outer = service.Begin(LoadingStage.Reading);
            var inner = service.Begin(LoadingStage.Validating);

            Assert.AreEqual(LoadingStage.Validating, service.Stage);

            inner.Dispose();
            Assert.IsTrue(service.IsActive, "The inner session ended the screen the outer one owns.");

            outer.Dispose();
            Assert.IsFalse(service.IsActive);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Report_WithNoSessionOpen_DoesNothing()
        {
            using var service = new LoadingScreenService();

            service.Report(LoadingStage.Saving);

            Assert.IsFalse(service.IsActive);
            Assert.AreEqual(LoadingStage.None, service.Stage);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Changed_FiresOncePerRealTransition()
        {
            using var service = new LoadingScreenService();

            var seen = new List<LoadingStage>();
            using var subscription = service.Changed.Subscribe(seen.Add);

            using (service.Begin(LoadingStage.Reading))
            {
                service.Report(LoadingStage.Reading);
                service.Report(LoadingStage.Resources);
            }

            CollectionAssert.AreEqual(
                new[] { LoadingStage.Reading, LoadingStage.Resources, LoadingStage.None }, seen);
        }

        // The screen swap: the state has to outlive every view, since the panel holding the one that
        // opened it is destroyed before the one that will close it exists.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BeginScreenLoad_StaysUpUntilTheIncomingScreenEndsIt()
        {
            using var service = new LoadingScreenService();

            service.BeginScreenLoad();
            Assert.IsTrue(service.IsActive, "A screen built mid-swap would find nothing to show.");

            service.Report(LoadingStage.Building);
            Assert.AreEqual(LoadingStage.Building, service.Stage);

            service.EndScreenLoad();
            Assert.IsFalse(service.IsActive);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EndScreenLoad_WithoutOne_DoesNothing()
        {
            using var service = new LoadingScreenService();

            service.EndScreenLoad();
            service.EndScreenLoad();

            Assert.IsFalse(service.IsActive);
        }

        // A scope with no entry point of its own never closes its swap session; the next swap has to,
        // or the screen is up forever.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BeginScreenLoad_Twice_ClosesTheAbandonedOne()
        {
            using var service = new LoadingScreenService();

            service.BeginScreenLoad();
            service.BeginScreenLoad();
            service.EndScreenLoad();

            Assert.IsFalse(service.IsActive);
        }

        // Same unwind as `BusyGateServiceTests`' last two: a session handed to an async operation is
        // released by that operation's `finally`, which on quit runs after the root scope disposed
        // this service. Publishing the stage change into a disposed Subject threw there.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Session_DisposedAfterTheService_DoesNotThrow()
        {
            var service = new LoadingScreenService();

            var session = service.Begin(LoadingStage.Saving);
            service.Dispose();

            Assert.DoesNotThrow(() => session.Dispose());
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Begin_AfterTheServiceIsDisposed_DoesNotThrow()
        {
            var service = new LoadingScreenService();
            service.Dispose();

            Assert.DoesNotThrow(() => service.Begin(LoadingStage.Reading).Dispose());
        }
    }
}