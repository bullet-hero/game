using BH.GamePlayer.Models;
using BH.SDK.Models.Enums.Settings;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    // A LAUNCH CARRIES THE WHOLE CHOICE, NOT AN ON/OFF. It replaced a bool, and the two assertions
    // here are what the rest of the game reads as "nobody chose a bot": the struct's own default, and
    // the one LevelPlayerInfo.Default hands to a screen that has not been opened yet.
    //
    // The second one is what a Game screen entered directly - with no launch screen behind it - falls
    // back to, and it has to be None rather than any playing bot. A player who never asked for a bot
    // must never find one holding their avatar.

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
