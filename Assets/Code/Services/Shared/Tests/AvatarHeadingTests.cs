using BH.Services.Shared.Avatars;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.Services.Shared.Tests
{
    // WHICH WAY THE AVATAR FACES, AND THE BOT THAT PROVED IT WAS READ OFF THE WRONG NUMBER. The warm
    // bot steers by TARGET and lands on its target every frame, so AvatarMovement.Step reports the
    // ROUTE's own speed rather than a walking one - and the travelling look, which is rightly gated
    // on that speed, was also deciding the heading. A route slower than a fifth of walking speed
    // therefore drew the avatar facing an idle quarter-turn while it slid along its plan: it walked
    // sideways, all run, with nothing functionally wrong.
    //
    // The rest of UpdateAvatar is not covered here for the reason AvatarSpeedTests already records
    // (it needs a live LevelPlayer); this is the decision split off from it.

    /// <summary>
    /// <see cref="AvatarController.ResolveHeading"/>: the heading follows the direction the avatar
    /// is driven in, not how fast it is being driven.
    /// </summary>
    public class AvatarHeadingTests
    {
        private const float Tolerance = 0.0001f;

        private const float Right = 0f;
        private const float Up = math.PI / 2f;
        private const float Idle = -math.PI / 2f;

        // A CRAWL IS STILL A DIRECTION. The magnitude is deliberately not read at all - a followed
        // route moving a hundredth of a unit a frame faces exactly where a sprint does.
        [TestCase(1f, 0f, Right)]
        [TestCase(0.0001f, 0f, Right)]
        [TestCase(0f, 5f, Up)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADrivenAvatar_FacesWhereItIsDriven(float x, float y, float expected)
            => Assert.AreEqual(expected,
                AvatarController.ResolveHeading(new float2(x, y), Up, Idle, false), Tolerance);

        // The travelling look is what the threshold gates, and it must not reach the heading: this is
        // the warm bot's whole case, since its route is slow enough to read as standing still.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ASlowDrive_StillTurnsTheAvatar_EvenWhenTheLookSaysItIsStanding()
        {
            var creeping = new float2(0f, -0.002f);

            Assert.AreEqual(AvatarController.ResolveHeading(creeping, Up, Idle, true),
                AvatarController.ResolveHeading(creeping, Up, Idle, false), Tolerance);
            Assert.AreEqual(-math.PI / 2f,
                AvatarController.ResolveHeading(creeping, Up, Idle, false), Tolerance);
        }

        // A ZERO DIRECTION IS "NO ANSWER", NOT "FACE +X". atan2(0, 0) is 0, so reading the angle off
        // the direction unconditionally swung the avatar to the right on every arrival - and
        // TravelHoldTime keeps the travelling branch alive for a tenth of a second after the last
        // moving frame, which is exactly when a chase arrives.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AnArrival_HoldsTheAngleWhileTheStopIsStillSettling()
            => Assert.AreEqual(Up, AvatarController.ResolveHeading(float2.zero, Up, Idle, true),
                Tolerance);

        // Once the hold has lapsed the avatar has genuinely stopped, and the idle snap is what it
        // settles onto - the one case where the heading answers to something other than travel.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AStoppedAvatar_SettlesOntoTheIdleSnap()
            => Assert.AreEqual(Idle, AvatarController.ResolveHeading(float2.zero, Up, Idle, false),
                Tolerance);

        // A dash launched from a standstill has a direction while nothing is "moving" - GetTargetMove
        // gives it the idle vector - and it must face the way it is thrown rather than the way it
        // stood.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ADashFromAStandstill_FacesItsOwnDirection()
            => Assert.AreEqual(Right,
                AvatarController.ResolveHeading(new float2(1f, 0f), Up, Up, true), Tolerance);
    }
}
