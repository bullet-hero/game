using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using NUnit.Framework;
using UniRx;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineToolModeService - the per-timeline tool and the two global snap toggles every
    /// button row renders. Resolve is the part with real logic: a timeline that cannot honour its
    /// own stored tool (a keyframe point has no span to trim) has to fall back rather than act on
    /// it, and must not lose the tool while doing so.
    /// </summary>
    [TestFixture]
    public class TimelineToolModeServiceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Defaults_AreSelectionEverywhereAndSnappingOn()
        {
            using var service = new TimelineToolModeService();

            foreach (TimelineToolScope scope in System.Enum.GetValues(typeof(TimelineToolScope)))
                Assert.AreEqual(TimelineToolMode.Selection, service.GetMode(scope), scope.ToString());

            Assert.IsTrue(service.SnapEnabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetMode_EmitsOncePerRealChange()
        {
            using var service = new TimelineToolModeService();
            var emitted = new List<TimelineToolScope>();
            using var subscription = service.OnModeChanged.Subscribe(emitted.Add);

            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Edges);
            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Edges);
            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Scissors);

            Assert.AreEqual(new[] { TimelineToolScope.Level, TimelineToolScope.Level }, emitted.ToArray());
            Assert.AreEqual(TimelineToolMode.Scissors, service.GetMode(TimelineToolScope.Level));
        }

        // THE WHOLE POINT OF THE SPLIT, and the one thing a global mode could not do: a blade chosen
        // on the level timeline belongs to the level timeline. Without this, picking Scissors to cut
        // one clip left it armed on every other tab as well.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetMode_ReachesOneScopeOnly()
        {
            using var service = new TimelineToolModeService();

            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Scissors);

            Assert.AreEqual(TimelineToolMode.Scissors, service.GetMode(TimelineToolScope.Level));
            Assert.AreEqual(TimelineToolMode.Selection, service.GetMode(TimelineToolScope.Audio));
            Assert.AreEqual(TimelineToolMode.Selection, service.GetMode(TimelineToolScope.Local));
            Assert.AreEqual(TimelineToolMode.Selection, service.GetMode(TimelineToolScope.Beat));
        }

        // What a tab change runs while ToolResetOnTabChange is on, and it is a SetMode like any
        // other - one emission, and only for the scope named.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResetMode_PutsOneScopeBackOnSelection()
        {
            using var service = new TimelineToolModeService();
            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Scissors);
            service.SetMode(TimelineToolScope.Audio, TimelineToolMode.Edges);

            var emitted = new List<TimelineToolScope>();
            using var subscription = service.OnModeChanged.Subscribe(emitted.Add);

            service.ResetMode(TimelineToolScope.Level);

            Assert.AreEqual(TimelineToolMode.Selection, service.GetMode(TimelineToolScope.Level));
            Assert.AreEqual(TimelineToolMode.Edges, service.GetMode(TimelineToolScope.Audio));
            Assert.AreEqual(new[] { TimelineToolScope.Level }, emitted.ToArray());
        }

        // Resetting what is already Selection emits nothing, so the tab-change wiring can fire on
        // every switch without a guard of its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResetMode_OnSelection_EmitsNothing()
        {
            using var service = new TimelineToolModeService();
            var emitted = 0;
            using var subscription = service.OnModeChanged.Subscribe(_ => emitted++);

            service.ResetMode(TimelineToolScope.Local);

            Assert.AreEqual(0, emitted);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ToggleSnap_FlipsAndEmits()
        {
            using var service = new TimelineToolModeService();
            var emitted = new List<bool>();
            using var subscription = service.OnSnapChanged.Subscribe(emitted.Add);

            service.ToggleSnap();
            service.ToggleSnap();

            Assert.AreEqual(new[] { false, true }, emitted.ToArray());
            Assert.IsTrue(service.SnapEnabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetSnap_ToTheSameValue_EmitsNothing()
        {
            using var service = new TimelineToolModeService();
            var emitted = 0;
            using var subscription = service.OnSnapChanged.Subscribe(_ => emitted++);

            service.SetSnap(true);

            Assert.AreEqual(0, emitted);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_UnsupportedMode_FallsBackToSelection()
        {
            using var service = new TimelineToolModeService();
            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Scissors);

            Assert.AreEqual(TimelineToolMode.Selection,
                service.Resolve(TimelineToolScope.Level, TimelineToolModeMask.Selection));
            Assert.AreEqual(TimelineToolMode.Selection,
                service.Resolve(TimelineToolScope.Level,
                    TimelineToolModeMask.Selection | TimelineToolModeMask.Edges));
            Assert.AreEqual(TimelineToolMode.Scissors,
                service.Resolve(TimelineToolScope.Level, TimelineToolModeMask.All));
        }

        // The Marquee flag is the one Resolve was missing a branch for, and the failure is silent:
        // the tool reads back as Selection on EVERY timeline, so the button depresses and no box is
        // ever drawn.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_Marquee_NeedsItsOwnFlag()
        {
            using var service = new TimelineToolModeService();
            service.SetMode(TimelineToolScope.Local, TimelineToolMode.Marquee);

            Assert.AreEqual(TimelineToolMode.Marquee,
                service.Resolve(TimelineToolScope.Local,
                    TimelineToolModeMask.Selection | TimelineToolModeMask.Marquee));
            Assert.AreEqual(TimelineToolMode.Selection,
                service.Resolve(TimelineToolScope.Local,
                    TimelineToolModeMask.Selection | TimelineToolModeMask.Edges
                                                   | TimelineToolModeMask.Scissors));
            Assert.AreEqual(TimelineToolMode.Marquee,
                service.Resolve(TimelineToolScope.Local, TimelineToolModeMask.All));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_KeepsTheStoredModeIntact()
        {
            using var service = new TimelineToolModeService();
            service.SetMode(TimelineToolScope.Level, TimelineToolMode.Edges);

            service.Resolve(TimelineToolScope.Level, TimelineToolModeMask.Selection);

            // A narrowed answer is what THIS timeline does with the tool, never a write - a view
            // asking with a smaller mask must not cost the author the tool they chose.
            Assert.AreEqual(TimelineToolMode.Edges, service.GetMode(TimelineToolScope.Level));
        }
    }
}