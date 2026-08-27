using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services.Bots;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // WHICH BOT PLAYS A KIND, ASKED WITHOUT A LEVEL BEHIND IT. BotService.CreateDriver is static and
    // takes its dependencies as one value precisely so this fixture can exist: standing up the real
    // dispatcher needs a PlayerService, which needs a LevelPlayer, which needs a camera, a volume and
    // a registry - none of which the mapping depends on.
    //
    // A DEFAULT BotDependencies IS ENOUGH, and that is not a shortcut. No driver constructor reads
    // anything it is handed - they store references and allocate on first use - so a driver can be
    // built from nothing and asked what it is. Nothing here TICKS one; what a driver does with its
    // dependencies is the corpus suite's question (Services.Game.Tests) and the reflex bot's own
    // tests in GamePlayer.Tests.

    public class BotDispatchTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_Reflex_IsTheReflexBot()
        {
            var driver = BotService.CreateDriver(BotKind.Reflex, default);

            Assert.IsInstanceOf<ReflexBotDriver>(driver);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_Warm_IsTheWarmBot()
        {
            var driver = BotService.CreateDriver(BotKind.Warm, default);

            Assert.IsInstanceOf<WarmBotDriver>(driver);
        }

        // NONE HAS NO DRIVER, and null rather than a do-nothing driver is the honest answer: "nobody
        // plays this" is a different statement from "somebody plays it and declines", and only the
        // second one is a bot the player chose.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_None_IsNobody()
        {
            Assert.IsNull(BotService.CreateDriver(BotKind.None, default));
        }

        // A SETTINGS FILE IS A FILE A PLAYER CAN EDIT. A kind nothing recognises must land on "the
        // player keeps control" rather than on an exception, so every failure in the dispatcher
        // degrades towards the hands holding the controller.
        [TestCase((BotKind)3)]
        [TestCase((BotKind)99)]
        [TestCase((BotKind)255)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_UnknownKind_IsNobodyRatherThanAThrow(BotKind kind)
        {
            Assert.IsNull(BotService.CreateDriver(kind, default));
        }

        // EVERY MEMBER IS ANSWERED. A kind added to the enum without an arm in the switch would drive
        // nothing and warn once per session - which is exactly what a player would report as "the bot
        // I picked does nothing", so it is worth failing here instead.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_EveryDeclaredKindExceptNone_HasADriver()
        {
            foreach (BotKind kind in System.Enum.GetValues(typeof(BotKind)))
            {
                var driver = BotService.CreateDriver(kind, default);

                if (kind == BotKind.None) Assert.IsNull(driver, "None must map to nobody");
                else Assert.IsNotNull(driver, $"{kind} is declared but nothing plays it");
            }
        }

        // TWO CALLS, TWO DRIVERS. The factory owns no state - caching a kind is BotService's job, and
        // that split is what keeps this checkable at all.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CreateDriver_IsAFactoryRatherThanACache()
        {
            var first = BotService.CreateDriver(BotKind.Warm, default);
            var second = BotService.CreateDriver(BotKind.Warm, default);

            Assert.AreNotSame(first, second);
        }
    }
}
