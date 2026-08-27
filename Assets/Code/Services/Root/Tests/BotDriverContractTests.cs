using BH.Services.Root.Services.Bots;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // THE HALF OF THE CONTRACT THAT SHIPS A BOT BEFORE ITS IMPLEMENTATION. IBotDriver.TryGetInput may
    // answer false, and what that means is not "an error happened" but "the player keeps their own
    // device this frame" - BaseAvatarService.GetInput falls straight through to the device on it.
    //
    // Warm Bot v1 is the whole of that path today, so these are the tests that guarantee choosing it
    // leaves a player in control rather than leaving them with an avatar that stands still.

    public class BotDriverContractTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_Declines_SoThePlayerKeepsControl()
        {
            using var driver = new WarmBotDriver();

            Assert.IsFalse(driver.TryGetInput(null, out _));
        }

        // IT EMITS NOTHING AS WELL AS CLAIMING NOTHING. A driver that answered false but wrote a
        // direction into the out parameter would be harmless today and a trap the first time a caller
        // read it before checking the bool.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_EmitsNothingAtAll()
        {
            using var driver = new WarmBotDriver();

            driver.TryGetInput(null, out var input);

            Assert.IsFalse(input.HasTarget);
            Assert.IsFalse(input.DashPressed);
            Assert.AreEqual(0f, input.Direction.x);
            Assert.AreEqual(0f, input.Direction.y);
        }

        // ASKED EVERY FRAME OF EVERY LEVEL. A driver is invalidated on every discontinuity - a load, a
        // start, a stop, an editor edit, a reseed - so one that has nothing to drop still has to
        // survive being told, however many times.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_SurvivesRepeatedInvalidationAndDisposal()
        {
            var driver = new WarmBotDriver();

            driver.Invalidate();
            driver.Invalidate();
            Assert.IsFalse(driver.TryGetInput(null, out _));

            driver.Dispose();
            driver.Dispose();
        }

        // WHAT "DECLINES" RESTS ON. AvatarInput.None is the value every gate in the avatar layer reads
        // as "no input this frame", and it is a default struct - so this pins that the default really
        // is empty rather than, say, a target at the origin.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AvatarInputNone_IsNoInput()
        {
            var none = AvatarInput.None;

            Assert.IsFalse(none.HasTarget);
            Assert.IsFalse(none.DashPressed);
            Assert.AreEqual(0f, none.Direction.x);
            Assert.AreEqual(0f, none.Direction.y);
        }
    }
}
