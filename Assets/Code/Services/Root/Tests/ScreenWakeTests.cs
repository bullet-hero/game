using BH.Services.Root.Models;
using BH.Services.Root.Services;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    // The gate is two fields rather than one, and the second is the one a reader drops: a level that
    // is LOADED is not a level that is PLAYING, and holding the display awake on the first would keep
    // a phone lit through a pause menu the player walked away from. The service writes a global the
    // OS owns, so the two directions are tested rather than the one - a hold that is never handed
    // back is a battery bug nobody attributes to this file.
    //
    // No Screen is touched here: Tick's write is guarded on a change, so `Held` is the whole of the
    // decision and the engine call is what follows from it.
    public class ScreenWakeTests
    {
        private static ScreenWakeService Service(out PlayData playData)
        {
            playData = new PlayData();
            return new ScreenWakeService(playData);
        }

        // `Screen.sleepTimeout` is a global that outlives the test run, and a case ending on a held
        // display would leave the Editor's own setting rewritten for the rest of the session.
        [TearDown]
        public void Restore() => Screen.sleepTimeout = SleepTimeout.SystemSetting;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoLevel_HoldsNothing()
        {
            var service = Service(out var playData);
            playData.levelInitialized = false;
            playData.playLevel = true;

            service.Tick();

            Assert.IsFalse(service.Held, "playLevel alone is a menu with no level behind it");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APausedLevel_HoldsNothing()
        {
            var service = Service(out var playData);
            playData.levelInitialized = true;
            playData.playLevel = false;

            service.Tick();

            Assert.IsFalse(service.Held, "a paused level is exactly when the system timeout should win");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APlayingLevel_HoldsTheDisplay()
        {
            var service = Service(out var playData);
            playData.levelInitialized = true;
            playData.playLevel = true;

            service.Tick();

            Assert.IsTrue(service.Held);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PausingAHeldLevel_HandsTheTimeoutBack()
        {
            var service = Service(out var playData);
            playData.levelInitialized = true;
            playData.playLevel = true;
            service.Tick();

            playData.playLevel = false;
            service.Tick();

            Assert.IsFalse(service.Held);
        }
    }
}
