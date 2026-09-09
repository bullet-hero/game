using BH.Core.Models;
using BH.Core.Models.Controls;
using BH.Core.Utils;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using NUnit.Framework;

namespace BH.Core.Tests
{
    // Two questions, tested apart because the whole design is that they are apart: ResolveLock is
    // what a phone is TOLD and is never reached on a desktop, ResolvePortrait is what every platform
    // MEASURES. A test that conflated them would be testing a system nobody built.
    //
    // The cases that matter are the three that cost something if they regress: the level outranking
    // the player's setting, the editor outranking both, and the hysteresis band - which exists
    // because a class flip is a full relayout of the panel, so an aspect sitting on the boundary
    // must not toggle it every frame.

    public class OrientationMathTests
    {
        #region IsHonoured

        [TestCase(PlatformKind.Desktop, false)]
        [TestCase(PlatformKind.Mobile, true)]
        [TestCase(PlatformKind.Console, false)]
        [TestCase(PlatformKind.XR, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void IsHonoured_IsMobileOnly(PlatformKind kind, bool expected)
        {
            Assert.AreEqual(expected, OrientationMath.IsHonoured(kind));
        }

        #endregion

        #region FromLevel

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLevel_NotSpecified_DefersToThePlayer()
        {
            foreach (var player in new[]
                     {
                         ScreenOrientationLock.Unlock,
                         ScreenOrientationLock.Horizontal,
                         ScreenOrientationLock.Vertical,
                     })
            {
                Assert.AreEqual(player,
                    OrientationMath.FromLevel(LevelOrientation.NotSpecified, player));
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FromLevel_AStatedPreference_IgnoresThePlayer()
        {
            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.FromLevel(LevelOrientation.Horizontal, ScreenOrientationLock.Vertical));
            Assert.AreEqual(ScreenOrientationLock.Vertical,
                OrientationMath.FromLevel(LevelOrientation.Vertical, ScreenOrientationLock.Horizontal));
            Assert.AreEqual(ScreenOrientationLock.Vertical,
                OrientationMath.FromLevel(LevelOrientation.Vertical, ScreenOrientationLock.Unlock));
        }

        #endregion

        #region ResolveLock

        // The rule the whole feature turns on. A level is a composition inside a frame and its
        // author chose that frame; while it plays, the author outranks the player.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLock_Level_BeatsThePlayerSetting()
        {
            Assert.AreEqual(ScreenOrientationLock.Vertical,
                OrientationMath.ResolveLock(OrientationContext.Level,
                    ScreenOrientationLock.Horizontal, LevelOrientation.Vertical));

            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveLock(OrientationContext.Level,
                    ScreenOrientationLock.Vertical, LevelOrientation.Horizontal));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLock_LevelNotSpecified_DefersToThePlayer()
        {
            Assert.AreEqual(ScreenOrientationLock.Vertical,
                OrientationMath.ResolveLock(OrientationContext.Level,
                    ScreenOrientationLock.Vertical, LevelOrientation.NotSpecified));

            // Unlock plus NotSpecified is the "no constraint at all" combination: the player turns
            // the phone mid-level and everything follows.
            Assert.AreEqual(ScreenOrientationLock.Unlock,
                OrientationMath.ResolveLock(OrientationContext.Level,
                    ScreenOrientationLock.Unlock, LevelOrientation.NotSpecified));
        }

        // THE SHIPPED ANSWER, COMPOSED FROM TWO DEFAULTS IN TWO ASSEMBLIES, which is why it is a
        // test rather than a comment: the rule players actually get is "free everywhere except the
        // editor, and except a level that locked itself" - and no single file says that. It is
        // InterfaceSettings' default (Unlock, moved there deliberately) meeting LevelSettings'
        // default (Horizontal, deliberately left) inside ResolveLock. Move either and this fails,
        // which is the point: the pair IS the feature.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ResolveLock_WithTheShippedDefaults_FreesEverythingButTheLevelAndTheEditor()
        {
            var player = new InterfaceSettings().ScreenOrientation;
            var level = new LevelSettings().Orientation;

            Assert.AreEqual(ScreenOrientationLock.Unlock, player,
                "The player's default is what frees the menu, the browser and the settings screens.");
            Assert.AreEqual(LevelOrientation.Horizontal, level,
                "A level's default is still a claim, which is what keeps a running level on its axis.");

            Assert.AreEqual(ScreenOrientationLock.Unlock,
                OrientationMath.ResolveLock(OrientationContext.Shell, player, level),
                "Outside a level nothing may hold the phone.");

            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveLock(OrientationContext.Level, player, level),
                "A level that declares an axis keeps it, whatever the player's own setting says.");

            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveLock(OrientationContext.Editor, player, level),
                "The editor answers to neither.");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLock_Editor_IsAlwaysHorizontal()
        {
            foreach (var player in new[]
                     {
                         ScreenOrientationLock.Unlock,
                         ScreenOrientationLock.Horizontal,
                         ScreenOrientationLock.Vertical,
                     })
            foreach (var level in new[]
                     {
                         LevelOrientation.NotSpecified,
                         LevelOrientation.Horizontal,
                         LevelOrientation.Vertical,
                     })
            {
                Assert.AreEqual(ScreenOrientationLock.Horizontal,
                    OrientationMath.ResolveLock(OrientationContext.Editor, player, level),
                    $"player {player}, level {level}");
            }
        }

        // The menu, the settings screen and the browser follow the player and nothing else - an open
        // level's preference must not leak into the screen the player returned to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveLock_Shell_NeverReadsTheLevel()
        {
            foreach (var player in new[]
                     {
                         ScreenOrientationLock.Unlock,
                         ScreenOrientationLock.Horizontal,
                         ScreenOrientationLock.Vertical,
                     })
            foreach (var level in new[]
                     {
                         LevelOrientation.NotSpecified,
                         LevelOrientation.Horizontal,
                         LevelOrientation.Vertical,
                     })
            {
                Assert.AreEqual(player,
                    OrientationMath.ResolveLock(OrientationContext.Shell, player, level),
                    $"player {player}, level {level}");
            }
        }

        #endregion

        #region ResolvePortrait

        // 9:16 and 9:21 are the phone shapes, 3:4 the portrait tablet, and 4:3 / 16:9 / 21:9 every
        // landscape shape the game already ships for.
        [TestCase(9f / 16f, true)]
        [TestCase(9f / 21f, true)]
        [TestCase(3f / 4f, true)]
        [TestCase(4f / 3f, false)]
        [TestCase(16f / 9f, false)]
        [TestCase(21f / 9f, false)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolvePortrait_TargetShapes(float aspect, bool expected)
        {
            Assert.AreEqual(expected, OrientationMath.ResolvePortrait(aspect, false));
            Assert.AreEqual(expected, OrientationMath.ResolvePortrait(aspect, true));
        }

        // Inside the band the answer is whatever it already was, entered from either side. Without
        // this a window dragged to square would restyle and relayout the whole panel every frame.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolvePortrait_HoldsItsStateInsideTheBand()
        {
            Assert.IsFalse(OrientationMath.ResolvePortrait(1f, false));
            Assert.IsTrue(OrientationMath.ResolvePortrait(1f, true));

            Assert.IsFalse(OrientationMath.ResolvePortrait(OrientationMath.PortraitEnterAspect + 0.01f, false));
            Assert.IsTrue(OrientationMath.ResolvePortrait(OrientationMath.PortraitExitAspect - 0.01f, true));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolvePortrait_FlipsAtTheBandEdges()
        {
            Assert.IsTrue(OrientationMath.ResolvePortrait(OrientationMath.PortraitEnterAspect, false));
            Assert.IsFalse(OrientationMath.ResolvePortrait(OrientationMath.PortraitExitAspect, true));
        }

        #endregion

        #region ResolveDisplayed

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDisplayed_Mobile_ShowsTheStoredValue()
        {
            Assert.AreEqual(ScreenOrientationLock.Unlock,
                OrientationMath.ResolveDisplayed(PlatformKind.Mobile,
                    ScreenOrientationLock.Unlock, portrait: true));

            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveDisplayed(PlatformKind.Mobile,
                    ScreenOrientationLock.Horizontal, portrait: true));
        }

        // On a desktop the row is an instrument: it reports the window's shape and ignores what is
        // stored, so a value chosen on a phone is displayed nowhere and overwritten nowhere.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ResolveDisplayed_Desktop_ShowsTheMeasuredOrientation()
        {
            Assert.AreEqual(ScreenOrientationLock.Vertical,
                OrientationMath.ResolveDisplayed(PlatformKind.Desktop,
                    ScreenOrientationLock.Horizontal, portrait: true));

            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveDisplayed(PlatformKind.Desktop,
                    ScreenOrientationLock.Vertical, portrait: false));

            // Never Unlock: a window has a shape, not a permission.
            Assert.AreEqual(ScreenOrientationLock.Horizontal,
                OrientationMath.ResolveDisplayed(PlatformKind.Desktop,
                    ScreenOrientationLock.Unlock, portrait: false));
        }

        #endregion
    }
}
