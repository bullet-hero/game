using System.Collections.Generic;
using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using NUnit.Framework;
using UniRx;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// TimelineToolModeService - the mode/snap state every timeline's button row renders. Resolve
    /// is the part with real logic: the mode is global, so a timeline that cannot honour it (a
    /// keyframe point has no span to trim) has to fall back rather than act on it.
    /// </summary>
    [TestFixture]
    public class TimelineToolModeServiceTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Defaults_AreSelectionAndSnappingOn()
        {
            using var service = new TimelineToolModeService();

            Assert.AreEqual(TimelineToolMode.Selection, service.ActiveMode);
            Assert.IsTrue(service.SnapEnabled);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SetMode_EmitsOncePerRealChange()
        {
            using var service = new TimelineToolModeService();
            var emitted = new List<TimelineToolMode>();
            using var subscription = service.OnModeChanged.Subscribe(emitted.Add);

            service.SetMode(TimelineToolMode.Edges);
            service.SetMode(TimelineToolMode.Edges);
            service.SetMode(TimelineToolMode.Scissors);

            Assert.AreEqual(new[] { TimelineToolMode.Edges, TimelineToolMode.Scissors }, emitted.ToArray());
            Assert.AreEqual(TimelineToolMode.Scissors, service.ActiveMode);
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
            service.SetMode(TimelineToolMode.Scissors);

            Assert.AreEqual(TimelineToolMode.Selection, service.Resolve(TimelineToolModeMask.Selection));
            Assert.AreEqual(TimelineToolMode.Selection,
                service.Resolve(TimelineToolModeMask.Selection | TimelineToolModeMask.Edges));
            Assert.AreEqual(TimelineToolMode.Scissors, service.Resolve(TimelineToolModeMask.All));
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
            service.SetMode(TimelineToolMode.Marquee);

            Assert.AreEqual(TimelineToolMode.Marquee,
                service.Resolve(TimelineToolModeMask.Selection | TimelineToolModeMask.Marquee));
            Assert.AreEqual(TimelineToolMode.Selection,
                service.Resolve(TimelineToolModeMask.Selection | TimelineToolModeMask.Edges
                    | TimelineToolModeMask.Scissors));
            Assert.AreEqual(TimelineToolMode.Marquee, service.Resolve(TimelineToolModeMask.All));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resolve_KeepsTheGlobalModeIntact()
        {
            using var service = new TimelineToolModeService();
            service.SetMode(TimelineToolMode.Edges);

            service.Resolve(TimelineToolModeMask.Selection);

            // Switching to a tab that cannot trim must not cost the author their tool - the mode is
            // global, only what THIS timeline does with it is narrowed.
            Assert.AreEqual(TimelineToolMode.Edges, service.ActiveMode);
        }
    }
}
