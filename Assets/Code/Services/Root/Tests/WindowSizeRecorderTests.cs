using BH.Core.Models.Controls;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // THE DECISION, NOT THE TIMER. What can go wrong here is not "did it wait long enough" but "did
    // it store a size that was never a choice": the screen's own size on a phone, the OS's idea of
    // maximized, a minimized window's nothing. Each of those is one line in ShouldRecord and one
    // case below, and none of them needs a window to exercise.
    [TestFixture]
    public class WindowSizeRecorderTests
    {
        private const int StoredWidth = 640;
        private const int StoredHeight = 480;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_DesktopWindowedAndMoved_IsTrue()
        {
            Assert.IsTrue(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, WindowMode.Windowed,
                1280, 720, StoredWidth, StoredHeight));
        }

        // The gate that keeps a phone out of this entirely: without it every rotation would write
        // the screen's own size into settings.json and save the file.
        [TestCase(PlatformKind.Mobile)]
        [TestCase(PlatformKind.Console)]
        [TestCase(PlatformKind.XR)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_OnAPlatformWithNoSettableWindow_IsFalse(PlatformKind platform)
        {
            Assert.IsFalse(WindowSizeRecorder.ShouldRecord(platform, WindowMode.Windowed,
                1280, 720, StoredWidth, StoredHeight));
        }

        // Neither full-screen mode has a size the player chose - theirs is the display's. A
        // maximized window is not in this list: the setting has no such member any more and
        // DisplayModeUtils.FromUnity reports one as Windowed, which is the point of that mapping.
        [TestCase(WindowMode.FullScreenWindow)]
        [TestCase(WindowMode.ExclusiveFullScreen)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_InAModeTheOsSizes_IsFalse(WindowMode mode)
        {
            Assert.IsFalse(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, mode,
                1280, 720, StoredWidth, StoredHeight));
        }

        [TestCase(0, 720)]
        [TestCase(1280, 0)]
        [TestCase(-1, -1)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_WithNoArea_IsFalse(int width, int height)
        {
            Assert.IsFalse(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, WindowMode.Windowed,
                width, height, StoredWidth, StoredHeight));
        }

        // Not merely wasteful: a write raises OnSettingsChanged and saves the file, so a window
        // sitting still at exactly the stored size would do both forever.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_AtTheSizeAlreadyStored_IsFalse()
        {
            Assert.IsFalse(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, WindowMode.Windowed,
                StoredWidth, StoredHeight, StoredWidth, StoredHeight));
        }

        // The zero sentinel means "not authored", so the first hand-resize of a fresh install has to
        // land - it is exactly the case where nothing is stored yet.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_OverTheNativeSentinel_IsTrue()
        {
            Assert.IsTrue(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, WindowMode.Windowed,
                1280, 720, 0, 0));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ShouldRecord_WhenOnlyOneAxisMoved_IsTrue()
        {
            Assert.IsTrue(WindowSizeRecorder.ShouldRecord(PlatformKind.Desktop, WindowMode.Windowed,
                StoredWidth, 1394, StoredWidth, StoredHeight));
        }
    }
}
