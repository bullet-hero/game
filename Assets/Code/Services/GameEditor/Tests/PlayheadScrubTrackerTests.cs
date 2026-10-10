using BH.Services.GameEditor.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class PlayheadScrubTrackerTests
    {
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NewTracker_IsNotScrubbing()
        {
            Assert.IsFalse(new PlayheadScrubTracker().IsScrubbing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void BeginThenEnd_ScrubsBetweenThem()
        {
            var tracker = new PlayheadScrubTracker();

            tracker.Begin();
            Assert.IsTrue(tracker.IsScrubbing);

            tracker.End();
            Assert.IsFalse(tracker.IsScrubbing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NestedBegin_NeedsEveryEnd()
        {
            var tracker = new PlayheadScrubTracker();

            tracker.Begin();
            tracker.Begin();
            tracker.End();
            Assert.IsTrue(tracker.IsScrubbing, "one scrub is still going");

            tracker.End();
            Assert.IsFalse(tracker.IsScrubbing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void EndWithoutBegin_IsIgnored_AndDoesNotGoNegative()
        {
            var tracker = new PlayheadScrubTracker();

            tracker.End();
            tracker.Begin();

            Assert.IsTrue(tracker.IsScrubbing, "a stray End must not eat the next Begin");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NotifyFrameScrubbed_ReachesSubscribers()
        {
            var tracker = new PlayheadScrubTracker();
            var count = 0;
            using var subscription = UniRx.ObservableExtensions.Subscribe(tracker.FrameScrubbed, _ => count++);

            tracker.NotifyFrameScrubbed();
            tracker.NotifyFrameScrubbed();

            Assert.AreEqual(2, count);
        }
    }
}
