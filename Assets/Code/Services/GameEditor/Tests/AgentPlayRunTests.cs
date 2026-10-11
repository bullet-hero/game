using System.Collections.Generic;
using BH.Services.GameEditor.Agent;
using BH.Services.Shared.Agent;
using NUnit.Framework;

namespace BH.Services.GameEditor.Tests
{
    public class AgentPlayRunTests
    {
        private sealed class FakeTransport : IAgentTransport
        {
            public readonly List<string> Calls = new();

            public float Time { get; set; }
            public bool Playing { get; set; }
            public int Frame { get; set; }

            public void SeekPaused(int frame)
            {
                Calls.Add("seek " + frame);
                Frame = frame;
                Playing = false;
            }

            public void Restore(float time, bool playing)
            {
                Calls.Add("restore");
                Time = time;
                Playing = playing;
            }

            public void Play()
            {
                Calls.Add("play");
                Playing = true;
            }

            public void Pause()
            {
                Calls.Add("pause");
                Playing = false;
            }
        }

        private static (FakeTransport, AgentPlayRun) Start(PlayheadAfterCapture after)
        {
            var transport = new FakeTransport { Time = 5f, Frame = 301 };
            var run = new AgentPlayRun(transport, after, 100, 160);
            run.Start();
            return (transport, run);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Finished_Return_PlaysTheRange_ThenPutsThePlayheadBack()
        {
            var (transport, run) = Start(PlayheadAfterCapture.Return);
            CollectionAssert.AreEqual(new[] { "seek 100", "play" }, transport.Calls);

            transport.Frame = 130;
            Assert.AreEqual(AgentPlayState.Playing, run.Tick(authorBusy: false));
            transport.Frame = 161;
            Assert.AreEqual(AgentPlayState.Finished, run.Tick(authorBusy: false));
            Assert.AreEqual(160, transport.Frame, "it stops on the last frame of the range");
            Assert.IsFalse(transport.Playing);

            Assert.AreEqual(AgentPlayheadOutcome.Returned, run.Release());
            Assert.AreEqual(5f, transport.Time);
            Assert.AreEqual("restore", transport.Calls[transport.Calls.Count - 1]);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Finished_FollowAi_StaysOnTheEndFrame_Paused()
        {
            var (transport, run) = Start(PlayheadAfterCapture.FollowAi);

            transport.Frame = 170;
            Assert.AreEqual(AgentPlayState.Finished, run.Tick(authorBusy: false));

            Assert.AreEqual(AgentPlayheadOutcome.FollowedAi, run.Release());
            Assert.AreEqual(160, transport.Frame);
            Assert.IsFalse(transport.Playing);
            CollectionAssert.DoesNotContain(transport.Calls, "restore");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AuthorBusy_Preempts_StopsTheSound_AndNeverRestores()
        {
            var (transport, run) = Start(PlayheadAfterCapture.Return);
            transport.Frame = 120;

            Assert.AreEqual(AgentPlayState.Preempted, run.Tick(authorBusy: true));
            Assert.IsFalse(transport.Playing, "the sound the AI started stops");
            Assert.AreEqual(120, transport.Frame, "where it is");

            Assert.AreEqual(AgentPlayheadOutcome.LeftToAuthor, run.Release());
            CollectionAssert.DoesNotContain(transport.Calls, "restore");
            Assert.AreEqual(AgentPlayState.Preempted, run.Tick(authorBusy: false), "a preempt is final");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void APauseTheRunDidNotMake_IsTheAuthors()
        {
            var (transport, run) = Start(PlayheadAfterCapture.Return);
            transport.Frame = 120;
            transport.Playing = false;

            Assert.AreEqual(AgentPlayState.Preempted, run.Tick(authorBusy: false));
            CollectionAssert.AreEqual(new[] { "seek 100", "play" }, transport.Calls, "nothing else is touched");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void AJumpBack_IsTheAuthors()
        {
            var (transport, run) = Start(PlayheadAfterCapture.Return);
            transport.Frame = 140;
            Assert.AreEqual(AgentPlayState.Playing, run.Tick(authorBusy: false));

            transport.Frame = 110;
            Assert.AreEqual(AgentPlayState.Preempted, run.Tick(authorBusy: false));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void ReleasedMidRange_StopsThePlayback_ThenRestores()
        {
            var (transport, run) = Start(PlayheadAfterCapture.Return);
            transport.Frame = 120;

            Assert.AreEqual(AgentPlayheadOutcome.Returned, run.Release());
            CollectionAssert.AreEqual(new[] { "seek 100", "play", "pause", "restore" }, transport.Calls);
            Assert.IsFalse(transport.Playing);
        }
    }
}
