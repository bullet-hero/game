using BH.Services.Root.Models;
using BH.Services.Root.Services;
using NUnit.Framework;
using UnityEngine;

namespace BH.Services.Root.Tests
{
    // Loaded is not playing: the display is held awake only while playing, and handed back after.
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
