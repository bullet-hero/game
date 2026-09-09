using BH.Services.Shared.Audio;
using NUnit.Framework;

namespace BH.Services.Shared.Tests
{
    // THE THROTTLE IS A CORRECTNESS GUARD, NOT POLISH. Several presses land in one frame with
    // nothing wrong happening (keyboard auto-repeat, a gamepad submit beside the pointer's own
    // click, a warning logged once per offending object), and the same short clip started eleven
    // times inside 30 ms adds up in phase as one loud transient rather than eleven quiet ones.
    //
    // PER ROLE is the half worth pinning hardest: a click must never swallow the error that
    // follows it, because those two are exactly the pair whose ORDER carries the meaning.

    /// <summary> How often one role may sound. </summary>
    public class UiSoundThrottleTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TheFirstTake_Succeeds()
        {
            var throttle = new UiSoundThrottle(0.05f);

            Assert.IsTrue(throttle.TryTake(UiSound.Click, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARepeatInsideTheWindow_IsDropped()
        {
            var throttle = new UiSoundThrottle(0.05f);

            throttle.TryTake(UiSound.Click, 10f);

            Assert.IsFalse(throttle.TryTake(UiSound.Click, 10.01f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ARepeatPastTheWindow_Sounds()
        {
            var throttle = new UiSoundThrottle(0.05f);

            throttle.TryTake(UiSound.Click, 10f);

            Assert.IsTrue(throttle.TryTake(UiSound.Click, 10.06f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void OneRole_DoesNotSwallowAnother()
        {
            var throttle = new UiSoundThrottle(0.05f);

            throttle.TryTake(UiSound.Click, 10f);

            Assert.IsTrue(throttle.TryTake(UiSound.Error, 10f));
        }

        // At time 0 - the first frame of a session, and every frame of an EditMode test - a table
        // zeroed rather than set to negative infinity would refuse every role exactly once.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TimeZero_IsNotItsOwnLastPlay()
        {
            var throttle = new UiSoundThrottle(0.05f);

            Assert.IsTrue(throttle.TryTake(UiSound.Confirm, 0f));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_ForgetsEveryRole()
        {
            var throttle = new UiSoundThrottle(0.05f);
            throttle.TryTake(UiSound.Click, 10f);

            throttle.Reset();

            Assert.IsTrue(throttle.TryTake(UiSound.Click, 10.01f));
        }
    }
}
