using System.Collections.Generic;
using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentPlayheadGripTests
    {
        private sealed class FakePlayhead : IAgentPlayhead
        {
            public readonly List<string> Calls = new();

            public float Time { get; set; }
            public bool Playing { get; set; }

            public void SeekPaused(int frame)
            {
                Calls.Add("seek " + frame);
                Time = frame / 60f;
                Playing = false;
            }

            public void Restore(float time, bool playing)
            {
                Calls.Add("restore");
                Time = time;
                Playing = playing;
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Return_PutsTimeAndPlayStateBack()
        {
            var playhead = new FakePlayhead { Time = 2.5f, Playing = true };
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);

            grip.Take();
            grip.Seek(120);

            Assert.AreEqual(AgentPlayheadOutcome.Returned, grip.Release());
            Assert.AreEqual(2.5f, playhead.Time);
            Assert.IsTrue(playhead.Playing);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FollowAi_StaysOnTheLastCapturedFrame_Paused()
        {
            var playhead = new FakePlayhead { Time = 2.5f, Playing = true };
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.FollowAi);

            grip.Take();
            grip.Seek(60);
            grip.Seek(120);

            Assert.AreEqual(AgentPlayheadOutcome.FollowedAi, grip.Release());
            Assert.AreEqual(120 / 60f, playhead.Time);
            Assert.IsFalse(playhead.Playing);
            CollectionAssert.DoesNotContain(playhead.Calls, "restore");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Preempted_NeverTouchesThePlayheadAgain()
        {
            var playhead = new FakePlayhead { Time = 2.5f };
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);

            grip.Take();
            grip.Seek(60);
            grip.Preempt();
            playhead.Time = 9f; // the author scrubbed

            Assert.IsFalse(grip.Seek(120), "no seek after a preempt");
            Assert.AreEqual(AgentPlayheadOutcome.LeftToAuthor, grip.Release());
            Assert.AreEqual(9f, playhead.Time);
            CollectionAssert.AreEqual(new[] { "seek 60" }, playhead.Calls);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Filmstrip_ReturnsToTheStateBeforeTheFirstSeek()
        {
            var playhead = new FakePlayhead { Time = 1f };
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);

            grip.Take();
            foreach (var frame in new[] { 10, 20, 30 }) grip.Seek(frame);
            grip.Release();

            Assert.AreEqual(1f, playhead.Time);
            Assert.AreEqual(30, grip.LastFrame);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void NoSeek_LeavesItUntouched_AndOnlyTheFirstReleaseActs()
        {
            var playhead = new FakePlayhead { Time = 1f };
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);

            grip.Take();
            Assert.AreEqual(AgentPlayheadOutcome.Untouched, grip.Release());

            var seeking = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);
            seeking.Take();
            seeking.Seek(5);
            seeking.Release();
            seeking.Release();

            CollectionAssert.AreEqual(new[] { "seek 5", "restore" }, playhead.Calls);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void SeekBeforeTake_DoesNothing()
        {
            var playhead = new FakePlayhead();
            var grip = new AgentPlayheadGrip(playhead, PlayheadAfterCapture.Return);

            Assert.IsFalse(grip.Seek(5));
            CollectionAssert.IsEmpty(playhead.Calls);
        }
    }
}
