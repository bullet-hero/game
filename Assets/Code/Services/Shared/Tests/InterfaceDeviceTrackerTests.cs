using BH.SDK.Models.Enums.Controls;
using BH.Services.Shared.Controls;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // Which switches are worth announcing; the sampling half needs live hardware and is checked by hand.

    /// <summary> That the indicator stays quiet about the obvious and speaks about a change. </summary>
    [TestFixture]
    public class InterfaceDeviceTrackerTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheFirstAnswerOfASession_IsNeverAnnounced()
        {
            var tracker = new InterfaceDeviceTracker();

            Assert.IsFalse(tracker.HasAnswer);
            Assert.IsFalse(tracker.Report(ControlDevice.KeyboardMouse),
                "arriving with a mouse is the case there is nothing to say about");
            Assert.AreEqual(ControlDevice.KeyboardMouse, tracker.Current);
        }

        // The case the whole thing exists for, and it holds whichever device the session opened
        // with - a player who starts on a pad and reaches for a mouse is told just as much.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASwitchAfterTheFirstAnswer_IsAnnounced()
        {
            var tracker = new InterfaceDeviceTracker();
            tracker.Report(ControlDevice.KeyboardMouse);

            Assert.IsTrue(tracker.Report(ControlDevice.Gamepad));
            Assert.IsTrue(tracker.Report(ControlDevice.KeyboardMouse));
        }

        // Reported every frame the device is in use, so "same as last time" has to be silent or the
        // indicator would never go away while a stick is held.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RepeatingTheCurrentDevice_AnnouncesNothing()
        {
            var tracker = new InterfaceDeviceTracker();
            tracker.Report(ControlDevice.Gamepad);

            Assert.IsFalse(tracker.Report(ControlDevice.Gamepad));
            Assert.IsFalse(tracker.Report(ControlDevice.Gamepad));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_MakesTheNextAnswerAFirstOneAgain()
        {
            var tracker = new InterfaceDeviceTracker();
            tracker.Report(ControlDevice.KeyboardMouse);

            tracker.Reset();

            Assert.IsFalse(tracker.HasAnswer);
            Assert.IsFalse(tracker.Report(ControlDevice.Gamepad));
        }
    }
}
