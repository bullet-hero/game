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
            Assert.IsFalse(DisplayModeUtils.IsResizable(WindowMode.MaximizedWindow));
        }
    }
}
