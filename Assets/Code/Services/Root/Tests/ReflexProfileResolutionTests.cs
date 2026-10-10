using BH.GamePlayer.Bots.Reflex.Models;
using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services.Bots;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // The three launches resolve to three distinct profiles; why: Docs/Bots/REFLEX_BOT.md (MenuArena).

    /// <summary>
    /// <see cref="ReflexBotDriver.ProfileFor"/> - the launch a reflex bot reads its tunables from.
    /// </summary>
    public class ReflexProfileResolutionTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALaunchFromTheMenu_IsARunAndTakesTheFullRing()
        {
            var info = new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 1234, LaunchSource.Menu);

            Assert.AreEqual(ReflexProfile.Game, ReflexBotDriver.ProfileFor(info));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheMenusOwnBackground_IsTheArenaRatherThanARun()
        {
            var info = new LevelPlayerInfo(false, BotKind.Reflex, 0, 1f, 0,
                LaunchSource.MenuBackground);

            Assert.AreEqual(ReflexProfile.MenuArena, ReflexBotDriver.ProfileFor(info));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheEditorsPreviewPlayer_KeepsOnlyPartOfTheHorizon()
        {
            var info = new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 0, LaunchSource.Editor);

            Assert.AreEqual(ReflexProfile.EditorPreview, ReflexBotDriver.ProfileFor(info));
        }

        // A LEVEL OPENED WITHOUT A LAUNCH SCREEN IS THE ORDINARY CASE, NOT AN ERROR, and the full
        // ring is the only answer that is correct everywhere - a bot that mistakes it for the arena
        // plays a run blind.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoLaunchAtAll_TakesTheFullRing()
        {
            Assert.AreEqual(ReflexProfile.Game, ReflexBotDriver.ProfileFor(default));
            Assert.AreEqual(ReflexProfile.Game,
                ReflexBotDriver.ProfileFor(new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f)));
        }

        // THE THREE PROFILES HAVE TO BE DISTINGUISHABLE, because the driver rebuilds its ring by
        // comparing the profile it resolved against the one it built with. Two launches collapsing
        // onto one member is exactly how the arena's settings survived into a run.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheThreeLaunchesThatMatter_ResolveToThreeDifferentProfiles()
        {
            var run = ReflexBotDriver.ProfileFor(
                new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 0, LaunchSource.Menu));
            var arena = ReflexBotDriver.ProfileFor(
                new LevelPlayerInfo(false, BotKind.Reflex, 0, 1f, 0, LaunchSource.MenuBackground));
            var preview = ReflexBotDriver.ProfileFor(
                new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 0, LaunchSource.Editor));

            Assert.AreNotEqual(run, arena);
            Assert.AreNotEqual(run, preview);
            Assert.AreNotEqual(arena, preview);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheSandbox_PlaysTheArenaProfile()
        {
            var sandbox = ReflexBotDriver.ProfileFor(
                new LevelPlayerInfo(false, BotKind.Reflex, 3, 1f, 0, LaunchSource.Sandbox));

            Assert.AreEqual(ReflexProfile.MenuArena, sandbox);
        }
    }
}
