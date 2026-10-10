using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // A launch carries WHICH bot. The default, and LevelPlayerInfo.Default (a Game screen entered with no
    // launch screen), must be None: a player who did not ask for a bot must never find one holding their
    // avatar.

    public class LevelPlayerInfoBotTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Default_ChoosesNoBot()
        {
            Assert.AreEqual(BotKind.None, LevelPlayerInfo.Default.Bot);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Uninitialized_ChoosesNoBot()
        {
            var info = default(LevelPlayerInfo);

            Assert.IsFalse(info.Initialized);
            Assert.AreEqual(BotKind.None, info.Bot);
        }

        [TestCase(BotKind.None)]
        [TestCase(BotKind.Reflex)]
        [TestCase(BotKind.Warm)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Constructor_KeepsTheChosenBot(BotKind bot)
        {
            var info = new LevelPlayerInfo(true, bot, 3, 1f);

            Assert.AreEqual(bot, info.Bot);
            Assert.IsTrue(info.Initialized);
        }
    }
}
