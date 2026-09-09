using System;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The SDK mirrors UnityEngine.FullScreenMode because it may not reference the engine at all, and
    // a mirror is only worth having while it stays a mirror. These sweep both enums whole rather
    // than checking a member or two, so a value Unity adds - or one this project adds and forgets to
    // map - fails here instead of on a player's desktop.

    public class DisplayModeUtilsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryWindowMode_RoundTrips()
        {
            foreach (WindowMode mode in Enum.GetValues(typeof(WindowMode)))
            {
                Assert.AreEqual(mode, DisplayModeUtils.FromUnity(DisplayModeUtils.ToUnity(mode)),
                    $"{mode} did not survive the round trip");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EveryUnityMode_HasItsOwnMirror()
        {
            foreach (FullScreenMode mode in Enum.GetValues(typeof(FullScreenMode)))
            {
                // THE ONE ENGINE MODE THE SETTING DOES NOT MIRROR, and it is a decision rather than
                // drift: WindowMode has no maximized member any more, because maximizing is
                // something the OS does TO a window rather than a mode a player picks - it earned
                // nothing Windowed does not, and cost a third state for the window, the setting and
                // the stored size to disagree about. So it folds into Windowed here, and the SIZE it
                // folds in with is the one the OS gave it, which is what a player who maximized
                // their window wants remembered.
                if (mode == FullScreenMode.MaximizedWindow)
                {
                    Assert.AreEqual(WindowMode.Windowed, DisplayModeUtils.FromUnity(mode),
                        "A maximized window is still a window, so the setting must read as one");
                    continue;
                }

                Assert.AreEqual(mode, DisplayModeUtils.ToUnity(DisplayModeUtils.FromUnity(mode)),
                    $"{mode} has no distinct WindowMode - the mirror has drifted");
            }
        }

        // An unmapped value is a hand-edited settings file, not a bug to throw on: a player whose
        // window mode is nonsense should still get a window.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnUnknownValue_ResolvesToTheDefault()
        {
            Assert.AreEqual(FullScreenMode.FullScreenWindow, DisplayModeUtils.ToUnity((WindowMode)200));
            Assert.AreEqual(WindowMode.FullScreenWindow, DisplayModeUtils.FromUnity((FullScreenMode)200));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyAWindowedModeIsResizable()
        {
            Assert.IsTrue(DisplayModeUtils.IsResizable(WindowMode.Windowed));
            Assert.IsFalse(DisplayModeUtils.IsResizable(WindowMode.ExclusiveFullScreen));
            Assert.IsFalse(DisplayModeUtils.IsResizable(WindowMode.FullScreenWindow));
        }

        // What an unauthored resolution resolves to hangs off this: a covering mode answers with the
        // display's own size, everything else with the window's. A maximized window is the case worth
        // pinning - it looks full screen and fills the work area instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OnlyTheFullScreenModesCoverTheDisplay()
        {
            Assert.IsTrue(DisplayModeUtils.CoversDisplay(WindowMode.ExclusiveFullScreen));
            Assert.IsTrue(DisplayModeUtils.CoversDisplay(WindowMode.FullScreenWindow));
            Assert.IsFalse(DisplayModeUtils.CoversDisplay(WindowMode.Windowed));
        }

        // The two answers are exclusive by construction rather than by coincidence: a window the
        // player can resize has no display-sized answer to give, and one covering the display cannot
        // be resized. A mode that ever answered true to both would make "native" ambiguous.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoModeIsBothResizableAndCovering()
        {
            foreach (WindowMode mode in Enum.GetValues(typeof(WindowMode)))
            {
                Assert.IsFalse(DisplayModeUtils.IsResizable(mode) && DisplayModeUtils.CoversDisplay(mode),
                    $"{mode} claims to cover the display and to be resizable at once");
            }
        }
    }
}
