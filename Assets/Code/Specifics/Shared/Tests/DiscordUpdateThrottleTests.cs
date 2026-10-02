using BH.Specifics.Shared.Steam.Discord;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    /// <summary> Rich Presence updates spaced inside Discord's rate limit. </summary>
    public class DiscordUpdateThrottleTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FirstAcquire_Succeeds()
            => Assert.That(new DiscordUpdateThrottle().TryAcquire(100.0), Is.True);

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AcquireInsideTheInterval_Fails()
        {
            var throttle = new DiscordUpdateThrottle();
            throttle.TryAcquire(100.0);

            Assert.That(throttle.TryAcquire(100.0 + DiscordUpdateThrottle.MinInterval - 0.1), Is.False);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AcquireAtTheInterval_Succeeds()
        {
            var throttle = new DiscordUpdateThrottle();
            throttle.TryAcquire(100.0);

            Assert.That(throttle.TryAcquire(100.0 + DiscordUpdateThrottle.MinInterval), Is.True);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NextAllowedAt_MovesOnlyOnSuccess()
        {
            var throttle = new DiscordUpdateThrottle();
            throttle.TryAcquire(100.0);
            var next = throttle.NextAllowedAt;

            throttle.TryAcquire(101.0);

            Assert.That(next, Is.EqualTo(100.0 + DiscordUpdateThrottle.MinInterval));
            Assert.That(throttle.NextAllowedAt, Is.EqualTo(next), "A refused acquire must not push the window.");

            throttle.TryAcquire(next);

            Assert.That(throttle.NextAllowedAt, Is.EqualTo(next + DiscordUpdateThrottle.MinInterval));
        }
    }
}
