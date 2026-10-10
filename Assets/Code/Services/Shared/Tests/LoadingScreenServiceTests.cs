using System.Collections.Generic;
using BH.Services.Shared.Progress;
using BH.Shared.Progress;
using NUnit.Framework;
using UniRx;

namespace BH.Services.Shared.Tests
{
    // NESTING: one visible load is several nested sessions; the screen-swap pair is the one non-lexical
    // session.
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

        // The swap session opens BEFORE the outgoing screen is torn down, so the stage it opens on has
        // to name that teardown. It used to open on `Reading`, which both said the wrong thing on
        // screen and charged a whole level's disposal to the one measurement that means "time on disk".
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BeginScreenLoad_OpensOnUnloading()
        {
            using var service = new LoadingScreenService();

            service.BeginScreenLoad();

            Assert.AreEqual(LoadingStage.Unloading, service.Stage);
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

        // Progress and cancel are opt-in: a stale number or a Cancel outliving its operation fails silently.

        #region Progress

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Progress_ByDefault_HasNoHonestNumber()
        {
            using var service = new LoadingScreenService();

            Assert.Less(service.Progress, 0f);

            using (service.Begin(LoadingStage.Reading))
                Assert.Less(service.Progress, 0f, "An ordinary stage must offer no number at all.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReportProgress_IsSaturated()
        {
            using var service = new LoadingScreenService();
            using var _ = service.Begin(LoadingStage.Baking);

            service.ReportProgress(2f);
            Assert.AreEqual(1f, service.Progress, 1e-4f);

            service.ReportProgress(0.25f);
            Assert.AreEqual(0.25f, service.Progress, 1e-4f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReportProgress_WithNoSessionOpen_IsDropped()
        {
            using var service = new LoadingScreenService();

            Assert.DoesNotThrow(() => service.ReportProgress(0.5f));
            Assert.Less(service.Progress, 0f);
        }

        // A number never outlives the stage that reported it - see SetStage.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ReportProgress_IsDroppedWhenTheStageMoves()
        {
            using var service = new LoadingScreenService();
            using var _ = service.Begin(LoadingStage.Baking);

            service.ReportProgress(0.5f);
            service.Report(LoadingStage.Building);

            Assert.Less(service.Progress, 0f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ProgressChanged_FiresOnEveryMove()
        {
            using var service = new LoadingScreenService();
            var seen = new List<float>();

            using var subscription = service.ProgressChanged.Subscribe(seen.Add);
            using var session = service.Begin(LoadingStage.Baking);

            service.ReportProgress(0.25f);
            service.ReportProgress(0.25f);
            service.ReportProgress(0.5f);

            Assert.AreEqual(new[] { 0.25f, 0.5f }, seen.ToArray());
        }

        #endregion

        #region Cancel

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CanCancel_OnlyWhileAnOperationOffersIt()
        {
            using var service = new LoadingScreenService();

            Assert.IsFalse(service.CanCancel);

            using (service.Begin(LoadingStage.Reading))
                Assert.IsFalse(service.CanCancel);

            using (service.Begin(LoadingStage.Baking, () => { }))
                Assert.IsTrue(service.CanCancel);

            Assert.IsFalse(service.CanCancel, "The offer outlived the session that made it.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_InvokesTheOfferOnce()
        {
            using var service = new LoadingScreenService();
            var cancelled = 0;

            using var session = service.Begin(LoadingStage.Baking, () => cancelled++);

            service.Cancel();
            service.Cancel();

            Assert.AreEqual(1, cancelled);
            Assert.IsFalse(service.CanCancel);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_WithNothingToCancel_DoesNothing()
        {
            using var service = new LoadingScreenService();

            Assert.DoesNotThrow(() => service.Cancel());
        }

        // The screen has to REDRAW when the offer appears, and the stage signal is what carries it -
        // a view that never hears about the button costs the player the only way out of a bake.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_BeingOffered_RaisesTheStageSignal()
        {
            using var service = new LoadingScreenService();
            var seen = 0;

            using var subscription = service.Changed.Subscribe(_ => seen++);
            using var session = service.Begin(LoadingStage.Baking, () => { });

            Assert.GreaterOrEqual(seen, 2, "The stage change and the cancel offer are both signals.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Cancel_NestedInsideAnotherSession_LeavesTheOuterOneRunning()
        {
            using var service = new LoadingScreenService();

            using var outer = service.Begin(LoadingStage.Reading);
            using (service.Begin(LoadingStage.Baking, () => { }))
                Assert.IsTrue(service.CanCancel);

            Assert.IsTrue(service.IsActive);
            Assert.IsFalse(service.CanCancel);
        }

        #endregion
    }
}