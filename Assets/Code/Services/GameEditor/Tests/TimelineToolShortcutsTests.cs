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
        public void CanApply_OnATimelineWithSpans_TakesEveryTool()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, true, TimelineToolMode.Selection));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, true, TimelineToolMode.Trim));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Prefab, true, TimelineToolMode.Blade));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Audio, true, TimelineToolMode.Blade));
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Events, true, TimelineToolMode.Trim));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CanApply_OnThePointsTimeline_TakesOnlySelection()
        {
            Assert.IsTrue(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Selection));
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Trim));
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Local, true, TimelineToolMode.Blade));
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
            Assert.IsFalse(TimelineToolShortcuts.CanApply(BottomPanelTab.Level, false, TimelineToolMode.Blade));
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

            foreach (var mode in new[] { TimelineToolMode.Selection, TimelineToolMode.Trim, TimelineToolMode.Blade })
            {
                service.SetMode(mode);
                Assert.AreEqual(mode, service.Resolve(TimelineToolShortcuts.MaskOf(mode)),
                    "a timeline supporting exactly this mode honours it");
            }
        }
    }
}
