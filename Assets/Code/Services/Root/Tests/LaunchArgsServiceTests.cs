using System;
using System.Collections.Generic;
using System.IO;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Models.Primitives;
using BH.Services.Root.Services;
using BH.Services.Shared.Launch;
using BH.Services.Shared.UI;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // "CONSUMED ONCE EACH" IS THE WHOLE POINT OF THIS SERVICE, and it is the half that cannot be
    // seen by reading the call site. `--game --level x` has to play that level on launch and then
    // leave the player alone: a request that is not spent fires again every time the player walks
    // back into the browser it landed them in, so the menu becomes unusable - Back replays the
    // level, forever, and nothing about the code at either end looks wrong.
    //
    // THE OTHER HALF IS THE OPPOSITE MISTAKE. A browser calls `TryTakeLevel` on EVERY scan update -
    // the list grows one level at a time - so a target that has not been found YET must leave the
    // request standing. Spending it on the first miss means a level named on the command line
    // simply never opens whenever it happens to be scanned second.
    //
    // Both are checkable here because `LaunchArgsResolver.EditorArgs` is an installable delegate:
    // the Editor never reads the process's own command line (it describes Unity, not this game), so
    // a test installs its own answer and the service parses it exactly as a launch would. Restoring
    // it in TearDown is not politeness - the field is static and outlives the fixture.

    /// <summary> LaunchArgsService: a request is spent on a match and only on a match, and each is
    /// spent exactly once. </summary>
    public class LaunchArgsServiceTests
    {
        private static readonly Guid TargetId = new("11111111-2222-3333-4444-555555555555");

#if UNITY_EDITOR
        private Func<string[]> _installed;

        [SetUp]
        public void SetUp() => _installed = LaunchArgsResolver.EditorArgs;

        [TearDown]
        public void TearDown() => LaunchArgsResolver.EditorArgs = _installed;

        private static LaunchArgsService WithArguments(params string[] arguments)
        {
            LaunchArgsResolver.EditorArgs = () => arguments;
            return new LaunchArgsService();
        }
#endif

        /// <summary> A level a browser would have found: valid, with an id and a folder. </summary>
        private static LevelMetaInfo Level(Guid id, string folder)
        {
            var meta = new LevelMeta { LevelId = new LevelId(id) };
            return new LevelMetaInfo(new DirectoryInfo(folder), meta);
        }

#if UNITY_EDITOR

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithNoArguments_NothingIsPending()
        {
            var service = WithArguments();

            Assert.IsFalse(service.HasPendingLevel);
            Assert.IsFalse(service.TryTakeAutoPlay());
            Assert.IsNull(service.BootScopeKey, "no screen was asked for, so the boot key is the manager's own");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TheEditorScreen_IsTheOneThatChangesTheBootKey()
        {
            Assert.AreEqual("Editor", WithArguments("--editor").BootScopeKey);
            Assert.IsNull(WithArguments("--menu").BootScopeKey);
            Assert.IsNull(WithArguments("--game").BootScopeKey);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ALevelTarget_IsPendingUntilItIsFound()
        {
            var service = WithArguments("--level", TargetId.ToString());

            Assert.IsTrue(service.HasPendingLevel);
        }

        // The one that keeps a menu usable: the request is spent by the match, and the second ask
        // comes back empty however many times a browser reopens.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeLevel_SpendsTheRequestOnTheMatch()
        {
            var service = WithArguments("--level", TargetId.ToString());
            var levels = new List<LevelMetaInfo> { Level(TargetId, "levels/target") };

            Assert.IsTrue(service.TryTakeLevel(levels, out var found));
            Assert.AreEqual(TargetId, found.Meta.LevelId.value);

            Assert.IsFalse(service.HasPendingLevel, "the request outlived the level it opened");
            Assert.IsFalse(service.TryTakeLevel(levels, out _), "a second browser visit replayed the launch");
        }

        // The other half: a browser asks on every scan tick, and a target that has not been scanned
        // yet must not spend the request.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeLevel_LeavesTheRequestStandingWhenNothingMatchesYet()
        {
            var service = WithArguments("--level", TargetId.ToString());
            var scannedSoFar = new List<LevelMetaInfo> { Level(Guid.NewGuid(), "levels/other") };

            Assert.IsFalse(service.TryTakeLevel(scannedSoFar, out _));
            Assert.IsTrue(service.HasPendingLevel, "a miss spent the request - a level scanned second never opens");

            scannedSoFar.Add(Level(TargetId, "levels/target"));

            Assert.IsTrue(service.TryTakeLevel(scannedSoFar, out var found));
            Assert.AreEqual(TargetId, found.Meta.LevelId.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeLevel_WithNoList_AsksNothingAndSpendsNothing()
        {
            var service = WithArguments("--level", TargetId.ToString());

            Assert.IsFalse(service.TryTakeLevel(null, out _));
            Assert.IsTrue(service.HasPendingLevel);
        }

        // An invalid entry is what a level whose read failed looks like in a browser's list, and it
        // has to be skipped rather than matched or thrown on.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeLevel_SkipsAnEntryThatFailedToRead()
        {
            var service = WithArguments("--level", TargetId.ToString());
            var levels = new List<LevelMetaInfo> { default, Level(TargetId, "levels/target") };

            Assert.IsTrue(service.TryTakeLevel(levels, out var found));
            Assert.AreEqual(TargetId, found.Meta.LevelId.value);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeAutoPlay_IsTrueExactlyOnce()
        {
            var service = WithArguments("--game", "--level", TargetId.ToString());

            Assert.IsTrue(service.TryTakeAutoPlay(), "--game did not ask for a run");
            Assert.IsFalse(service.TryTakeAutoPlay(), "the run request was spent twice");
        }

        // The menu is a screen the player walks back INTO - out of the editor, out of a run - so a
        // settings request that survived would reopen itself every time and the argument would be
        // one the player cannot get out from under without quitting.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeSettings_IsTrueExactlyOnce()
        {
            var service = WithArguments("--settings");

            Assert.IsNull(service.BootScopeKey, "--settings booted something other than the menu");
            Assert.IsTrue(service.TryTakeSettings(out var tab), "--settings did not ask for the settings screen");
            Assert.IsNull(tab, "no tab was named, so the screen keeps the page it was left on");
            Assert.IsFalse(service.TryTakeSettings(out _), "the settings request was spent twice");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryTakeSettings_CarriesTheTabThatWasNamed()
        {
            var service = WithArguments("--settings", "graphics");

            Assert.IsTrue(service.TryTakeSettings(out var tab));
            Assert.AreEqual(SettingsTab.Graphics, tab);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithoutTheSettingsScreen_NothingOpensSettings()
        {
            Assert.IsFalse(WithArguments("--menu").TryTakeSettings(out _));
            Assert.IsFalse(WithArguments().TryTakeSettings(out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void WithoutTheGameScreen_NothingAutoPlays()
        {
            Assert.IsFalse(WithArguments("--level", TargetId.ToString()).TryTakeAutoPlay());
            Assert.IsFalse(WithArguments("--menu").TryTakeAutoPlay());
        }

        // A command-line run IS a menu run - it records statistics and resolves the shipped reflex
        // profile - because being able to start it without clicking does not make it a different
        // kind of run.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void PlayerInfo_LaunchesAsAMenuRun()
        {
            var service = WithArguments("--game", "--level", TargetId.ToString());

            Assert.AreEqual(BH.GamePlayer.Models.LaunchSource.Menu, service.PlayerInfo.LaunchSource);
        }

        // Nothing on the command line can stop the boot: a target nothing matches simply leaves the
        // client on its usual screen with the request still standing and no exception anywhere.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void AnUnrecognisedTarget_IsCarriedRatherThanThrown()
        {
            var service = WithArguments("--level", "a-folder-that-does-not-exist");

            Assert.IsTrue(service.HasPendingLevel);
            Assert.DoesNotThrow(() => service.TryTakeLevel(new List<LevelMetaInfo>(), out _));
            Assert.IsTrue(service.HasPendingLevel);
        }
#endif
    }
}