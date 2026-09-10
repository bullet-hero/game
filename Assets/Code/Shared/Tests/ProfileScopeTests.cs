using BH.Shared.Profiling;
using NUnit.Framework;

namespace BH.Shared.Tests
{
    // WHAT CAN BE PINNED HERE AND WHAT CANNOT. A profiler marker's timings are the profiler's own
    // business and there is no supported way to read a marker back in an EditMode test - so these
    // pin the CONTRACT rather than the measurement: a scope may be opened and closed on every path,
    // nesting balances, and nothing here throws or allocates its way into a caller's hot loop.
    //
    // The tests run in the Editor, where `UNITY_EDITOR` satisfies the gate on its own, so what they
    // exercise is the LIVE implementation - the one that really opens ProfilerMarker scopes. The
    // disabled form has no behaviour to test beyond compiling, which the release build proves.
    [TestFixture]
    public class ProfileScopeTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scope_OpensAndCloses_WithoutThrowing()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Profile.Simulate())
                {
                }
            });
        }

        // Every stage marker, because a marker built with a malformed name or a category that failed
        // to register throws where it is created, and these are created lazily on first use.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void EveryCoreScope_CanBeOpened()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Profile.BuildFrame()) { }
                using (Profile.Regrow()) { }
                using (Profile.ApplyEffects()) { }
                using (Profile.ApplyTexts()) { }
                using (Profile.ApplyPostProcessing()) { }
                using (Profile.ApplyAudio()) { }
                using (Profile.Collision()) { }
                using (Profile.EffectJobs()) { }
                using (Profile.TextJobs()) { }
                using (Profile.OverlapJobs()) { }
                using (Profile.RenderInstances()) { }
                using (Profile.TimelineRedraw()) { }
                using (Profile.HierarchyRebuild()) { }
                using (Profile.InspectorRebind()) { }
            });
        }

        // The shape `LevelPlayer.Simulate` actually uses: one scope around the whole method and one
        // per stage inside it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scopes_Nest()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Profile.Simulate())
                {
                    using (Profile.BuildFrame())
                    {
                    }

                    using (Profile.ApplyEffects())
                    {
                    }
                }
            });
        }

        // An early return closing the scope on its way out is the whole reason the scope form exists
        // where `[Conditional]` pairs would be cheaper - a pair would have to be balanced by hand on
        // every path through a method full of conditional work.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Scope_ClosesOnAnEarlyReturn()
        {
            Assert.DoesNotThrow(() => ReturnsEarly());
            Assert.DoesNotThrow(() =>
            {
                using (Profile.Simulate())
                {
                }
            });
        }

        private static int ReturnsEarly()
        {
            using var _ = Profile.Simulate();
            return 1;
        }

        // A view names its marker, so the catalog builds one per (name, stage) and keeps it. Asking
        // twice must not build twice, and asking for an unknown name must not throw.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ViewScope_IsBuiltPerNameAndStage()
        {
            Assert.DoesNotThrow(() =>
            {
                using (Profile.View("SomeView", ViewStage.Initialize)) { }
                using (Profile.View("SomeView", ViewStage.Show)) { }
                using (Profile.View("SomeView", ViewStage.Hide)) { }
                using (Profile.View("SomeView", ViewStage.Dispose)) { }
                using (Profile.View("AnotherView", ViewStage.Show)) { }
                using (Profile.View("SomeView", ViewStage.Show)) { }
            });
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void CensusPair_BeginsAndEnds()
        {
            Assert.DoesNotThrow(() =>
            {
                Profile.BeginCensus();
                Profile.EndCensus();
            });
        }
    }
}
