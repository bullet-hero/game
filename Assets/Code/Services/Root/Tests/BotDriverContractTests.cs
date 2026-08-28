using BH.SDK.Models.Enums.Settings;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared.Avatars;
using NUnit.Framework;

namespace BH.Services.Root.Tests
{
    // THE HALF OF THE CONTRACT THAT HANDS THE AVATAR BACK. IBotDriver.TryGetInput may answer false,
    // and what that means is not "an error happened" but "the player keeps their own device this
    // frame" - BaseAvatarService.GetInput falls straight through to the device on it.
    //
    // THE WARM BOT PLAYS NOW, AND THIS PATH IS STILL THE ONE THAT MATTERS MOST ON IT. A driver with no
    // route is what a CANCELLED bake leaves behind, and cancelling is the player saying "start the
    // level, I will steer" - so these tests are the guarantee that pressing Cancel leaves them in
    // control rather than with an avatar that stands still. Same answer for a bake that failed, and
    // for a route belonging to a different level.
    //
    // NULL DEPENDENCIES ARE THE POINT, NOT A SHORTCUT. A driver with no route must answer before it
    // touches anything, and passing nulls is what proves it does: if the declining path ever grew a
    // read of the level, the player time or the settings, these throw instead of going quietly wrong
    // in the one moment a player has no bot and does not know it.

    public class BotDriverContractTests
    {
        private static WarmBotDriver Unbaked()
            => new(null, null, null, null, null, null, null, null);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_WithNoRoute_Declines_SoThePlayerKeepsControl()
        {
            using var driver = Unbaked();

            Assert.IsFalse(driver.TryGetInput(null, out _));
        }

        // IT EMITS NOTHING AS WELL AS CLAIMING NOTHING. A driver that answered false but wrote a
        // direction into the out parameter would be harmless today and a trap the first time a caller
        // read it before checking the bool.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_WithNoRoute_EmitsNothingAtAll()
        {
            using var driver = Unbaked();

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
            var driver = Unbaked();

            driver.Invalidate();
            driver.Invalidate();
            Assert.IsFalse(driver.TryGetInput(null, out _));

            driver.Dispose();
            driver.Dispose();
        }

        // NOTHING WAS BAKED, SO NOTHING IS CLAIMED. The outcome is what a screen would read to tell a
        // cancelled bake apart from one that ran and found nothing, and a driver that has never been
        // asked must say neither.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Warm_BeforeAnyBake_ClaimsNothing()
        {
            using var driver = Unbaked();

            Assert.AreEqual(BotPrebakeOutcome.None, driver.Outcome);
            Assert.IsNull(driver.Route);
        }

        // THE OPTIONAL CAPABILITY IS ON THE WARM BOT AND ON NOTHING ELSE, which is what keeps
        // BotService.PrepareAsync a type check rather than a switch - and what stops the next bot
        // doing work in a hook because the hook exists.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Prebake_IsOfferedByTheWarmBotAlone()
        {
            using var warm = Unbaked();
            var reflex = BotService.CreateDriver(BotKind.Reflex, default);

            Assert.IsInstanceOf<IBotPrebake>(warm);
            Assert.IsNotInstanceOf<IBotPrebake>(reflex);

            reflex?.Dispose();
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
