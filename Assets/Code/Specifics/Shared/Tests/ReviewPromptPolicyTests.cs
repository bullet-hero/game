using System;
using BH.Specifics.Shared.Store;
using Cysharp.Threading.Tasks;
using NUnit.Framework;

namespace BH.Specifics.Shared.Tests
{
    /// <summary> The rating prompt's threshold and cooldown, and the throttle applying them. </summary>
    public class ReviewPromptPolicyTests
    {
        private static readonly DateTime Now = new(2026, 10, 13, 12, 0, 0, DateTimeKind.Utc);

        private sealed class Fake
        {
            public string Stored;
            public int Requests;
            public bool Throw;
            public DateTime Clock = Now;

            public Func<int, UniTask> Wrap() => StoreReviewThrottle.Wrap(Request, () => Stored,
                v => Stored = v, () => Clock);

            private UniTask Request()
            {
                Requests++;
                if (Throw) throw new InvalidOperationException("store failed");
                return UniTask.CompletedTask;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BelowThreshold_DoesNotAsk()
        {
            var fake = new Fake();

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels - 1).Forget();

            Assert.That(fake.Requests, Is.Zero);
            Assert.That(fake.Stored, Is.Null);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AtThreshold_AsksAndRecords()
        {
            var fake = new Fake();

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.EqualTo(1));
            Assert.That(fake.Stored, Is.EqualTo(Now.ToString("O")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void InsideCooldown_DoesNotAsk()
        {
            var lastAsked = Now - ReviewPromptPolicy.Cooldown + TimeSpan.FromSeconds(1);
            var fake = new Fake { Stored = lastAsked.ToString("O") };

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.Zero);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ExactlyAtCooldown_Asks()
        {
            var fake = new Fake { Stored = (Now - ReviewPromptPolicy.Cooldown).ToString("O") };

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.EqualTo(1));
            Assert.That(fake.Stored, Is.EqualTo(Now.ToString("O")));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ClockMovedBackwards_DoesNotAsk()
        {
            var fake = new Fake { Stored = (Now + TimeSpan.FromDays(1)).ToString("O") };

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.Zero);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GarbageInStorage_CountsAsNeverAsked()
        {
            var fake = new Fake { Stored = "not a date" };

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.EqualTo(1));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ThrowingRequest_StillRecordsTheAsk()
        {
            var fake = new Fake { Throw = true };

            fake.Wrap()(ReviewPromptPolicy.MinCompletedLevels).Forget();

            Assert.That(fake.Requests, Is.EqualTo(1));
            Assert.That(fake.Stored, Is.EqualTo(Now.ToString("O")));
        }
    }
}
