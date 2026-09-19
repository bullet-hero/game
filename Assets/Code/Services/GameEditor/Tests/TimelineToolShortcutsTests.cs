using BH.Services.GameEditor.Models;
using BH.Services.GameEditor.Services;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    // THE PRESS THAT DOES NOTHING IS THE FEATURE. The tool is one session-long choice shared by
    // every timeline (TimelineToolModeService), and the Local tab draws keyframe POINTS - nothing
    // there has a span to trim or cut. A shortcut that "helpfully" fell back to Selection would let
    // one press on that tab throw away the tool the author picked for the Level tab, which is the
    // only state this service keeps; the drawing-time fallback (Resolve) is a different question and
    // writes nothing back.
    public class TimelineToolShortcutsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_OnATimelineWithSpans_TakesTheSpanTools()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, true, TimelineToolMode.Selection));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, true, TimelineToolMode.Edges));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Scissors));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Audio, true, TimelineToolMode.Scissors));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Events, true, TimelineToolMode.Edges));
        }

        // A BOX SELECTS RATHER THAN EDITS, so it reaches every tab that has a selection to add to -
        // Prefab included, since its timeline drives the ordinary scope-relative selection now. The
        // one thing still refused is a press with the panel down.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_Marquee_ReachesEverySelectionTimeline()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, true, TimelineToolMode.Marquee));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Audio, true, TimelineToolMode.Marquee));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Events, true, TimelineToolMode.Marquee));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Marquee));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Marquee));

            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, false, TimelineToolMode.Marquee));
        }

        // Local is what keeps the mask from being vacuous now that Prefab takes all four: a tab whose
        // items are keyframe POINTS has no span to trim and nothing to cut in half.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_Prefab_TakesEveryTool()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Selection));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Edges));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Scissors));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_OnThePointsTimeline_RefusesTheSpanTools()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Selection));
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Edges));
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Scissors));
        }

        // Polled without focus, so with the panel down there is no timeline on screen to take the
        // press at all - and the letters are bare ones, live everywhere else in the editor.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_WithTheBottomPanelClosed_TakesNothing()
        {
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, false, TimelineToolMode.Selection));
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, false, TimelineToolMode.Scissors));
        }

        // The mask this answers in is the one TimelineToolModeService.Resolve reads, and the two
        // must agree on which flag a mode is - they are written out separately.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void MaskOf_MatchesWhatTheServiceResolvesAgainst()
        {
            using var service = new TimelineToolModeService();

            foreach (var mode in new[]
                     {
                         TimelineToolMode.Selection, TimelineToolMode.Edges, TimelineToolMode.Scissors,
                         TimelineToolMode.Marquee,
                     })
            {
                service.SetMode(TimelineToolScope.Level, mode);
                Assert.AreEqual(mode,
                    service.Resolve(TimelineToolScope.Level, TimelineToolShortcuts.MaskOf(mode)),
                    "a timeline supporting exactly this mode honours it");
            }
        }

        // ScopeOf is the one place the panel's tabs and the tool scopes meet, so a tab added to
        // one enum and forgotten in the other reads as "the Level timeline's tool moved" rather
        // than as an error. Every tab has to name a scope of its own.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ScopeOf_GivesEveryTabItsOwnSlot()
        {
            var seen = new System.Collections.Generic.HashSet<TimelineToolScope>();

            foreach (BottomPanelTab tab in System.Enum.GetValues(typeof(BottomPanelTab)))
                Assert.IsTrue(seen.Add(TimelineToolShortcuts.ScopeOf(tab)), tab.ToString());
        }
    }
}
