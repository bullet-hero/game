using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // F11 is one decision and a two-sided memory, and the memory is the part worth pinning: a
    // toggle that always returned FullScreenWindow would look correct in every screenshot and would
    // still have thrown away the mode the player actually chose. Both directions are asserted from
    // the same pair of fields, because that is the property - press it twice and you are back.
    //
    // Pure and static for the reason InputPlatformRules is: there is no window here, no engine and
    // no settings file, so the whole of the decision runs in a test that could not open one.
    public class FullscreenToggleTests
    {
        private static WindowMode Next(WindowMode current, ref WindowMode fullScreen, ref WindowMode windowed)
            => FullscreenToggleService.Next(current, ref fullScreen, ref windowed);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Next_FromTheDefaults_GoesBothWays()
        {
            var full = WindowMode.FullScreenWindow;
            var windowed = WindowMode.Windowed;

            Assert.AreEqual(WindowMode.Windowed, Next(WindowMode.FullScreenWindow, ref full, ref windowed));
            Assert.AreEqual(WindowMode.FullScreenWindow, Next(WindowMode.Windowed, ref full, ref windowed));
        }

        // The whole point of remembering: a player on exclusive full screen who presses F11 twice
        // gets exclusive full screen back, not the borderless one the game happens to default to.
        [TestCase(WindowMode.ExclusiveFullScreen, WindowMode.Windowed)]
        [TestCase(WindowMode.FullScreenWindow, WindowMode.Windowed)]
        [TestCase(WindowMode.ExclusiveFullScreen, WindowMode.MaximizedWindow)]
        [TestCase(WindowMode.FullScreenWindow, WindowMode.MaximizedWindow)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Next_TwicePutsThePlayerBack(WindowMode covering, WindowMode windowedMode)
        {
            var full = WindowMode.FullScreenWindow;
            var windowed = WindowMode.Windowed;

            // Start windowed in the mode under test, so the pair learns that side first.
            Assert.AreEqual(WindowMode.FullScreenWindow, Next(windowedMode, ref full, ref windowed));

            // Then arrive on the covering mode under test and come back out of it.
            Assert.AreEqual(windowedMode, Next(covering, ref full, ref windowed));
            Assert.AreEqual(covering, Next(windowedMode, ref full, ref windowed));
        }

        // MaximizedWindow is on the windowed side of the line, which is DisplayModeUtils.CoversDisplay's
        // answer and not this type's: it fills the work area rather than the display.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Next_TreatsMaximizedAsWindowed()
        {
            var full = WindowMode.ExclusiveFullScreen;
            var windowed = WindowMode.Windowed;

            Assert.AreEqual(WindowMode.ExclusiveFullScreen,
                Next(WindowMode.MaximizedWindow, ref full, ref windowed));
            Assert.AreEqual(WindowMode.MaximizedWindow, windowed,
                "the maximised window is what F11 has to come back to");
        }

        // Both halves are written on every press, not only the side being left - so a mode picked
        // from the dropdown between two presses is what the next press returns to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Next_FollowsAModeChangedElsewhere()
        {
            var full = WindowMode.FullScreenWindow;
            var windowed = WindowMode.Windowed;

            // The player picked Exclusive in the dropdown; the next press has to learn it.
            Assert.AreEqual(WindowMode.Windowed,
                Next(WindowMode.ExclusiveFullScreen, ref full, ref windowed));
            Assert.AreEqual(WindowMode.ExclusiveFullScreen, full);
        }
    }
}
