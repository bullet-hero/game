using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // Every default that decides whether a bot plays (launch default, launch zero, fresh settings) says no.

    public class BotDefaultsTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ALaunchNobodyConfigured_HasNoBot()
        {
            Assert.AreEqual(BotKind.None, LevelPlayerInfo.Default.Bot);
        }

        // A Game screen entered directly - no launch screen behind it - reads an uninitialised struct,
        // so the enum's own zero is what answers, not the Default above.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnUninitialisedLaunch_HasNoBot()
        {
            var info = default(LevelPlayerInfo);

            Assert.IsFalse(info.Initialized);
            Assert.AreEqual(BotKind.None, info.Bot);
        }

        // The editor's preview player is a BOOL rather than a kind, because only the reflex bot fits
        // that screen - see EditorPlayerSettings. Off is what a fresh settings file is born with, and
        // off is what Reset goes back to.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AFreshSettingsFile_LeavesThePreviewPlayerToTheAuthor()
        {
            var settings = new UserSettings();

            Assert.IsFalse(settings.GameEditor.Player.BotControl);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Reset_TurnsThePreviewPlayersBotBackOff()
        {
            var settings = new UserSettings();
            settings.GameEditor.Player.BotControl = true;

            settings.Reset();

            Assert.IsFalse(settings.GameEditor.Player.BotControl);
        }

        // AND THE DEFAULT RESOLVES TO NOBODY PLAYING, which is the statement the three above are
        // really making: whatever route a default arrives by, the dispatcher builds no driver for it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheDefaultKind_ResolvesToNobodyPlaying()
        {
            Assert.IsNull(Services.Bots.BotService.CreateDriver(default(LevelPlayerInfo).Bot, default));
        }
    }
}
