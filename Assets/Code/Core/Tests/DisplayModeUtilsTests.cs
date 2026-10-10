using System;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;
using UnityEngine;

namespace BH.Core.Tests
{
    // The SDK mirrors UnityEngine.FullScreenMode: both enums are swept whole so a new value fails here.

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
                // The one engine mode not mirrored, by decision: WindowMode has no maximized member
                // (the OS does that TO a window), so it folds into Windowed with the size the OS gave it.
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
