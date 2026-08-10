using BH.GamePlayer.Models.Audio;
using NUnit.Framework;
using Unity.Mathematics;

namespace BH.GamePlayer.Tests
{
    /// <summary>
    /// TrackTimeControl's whole job is deciding "seek, nudge, or leave alone" - see AudioProvider,
    /// which is the only consumer. Three of these cases are regressions: pausing used to report a
    /// desync forever, which made every pause play an audible scrub burst; playback used to report
    /// one never, so real drift accumulated with nothing correcting it; and then it reported one
    /// every few frames, because the position it compared against was AudioSource.time, which is a
    /// per-audio-buffer staircase rather than a playback position.
    /// </summary>
    [TestFixture]
    public class TrackTimeControlTests
    {
        // AudioGraphicsSettings' own defaults - jump threshold, dead zone, rate correction.
        private static readonly TrackSyncSettings Sync = new(0.05f, 0.02f, 0.02f);
        private const float Frame = 1f / 60f;
        private const float Epsilon = 0.0001f;

        // Starts a track the way AudioProvider does - the first Resolve has no anchor to extrapolate
        // from, so it always places the position - and hands back the clock it left off at.
        private static double Start(ref TrackTimeControl control, double dspTime, float clipTime, float pitch)
        {
            Assert.IsTrue(control.Resolve(dspTime, clipTime, true, pitch, Sync).Seek,
                "a track without an anchor must place its position");
            return dspTime;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void FirstFrame_HasNoAnchor_Seeks()
        {
            var control = new TrackTimeControl();

            Assert.IsTrue(control.Resolve(100d, 0f, true, 1f, Sync).Seek);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void RequestSeek_ForcesOneSeek_ThenStopsAsking()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 5f, 1f);

            control.RequestSeek();
            Assert.IsTrue(control.Resolve(dsp + Frame, 5f + Frame, true, 1f, Sync).Seek);
            Assert.IsFalse(control.Resolve(dsp + 2 * Frame, 5f + 2 * Frame, true, 1f, Sync).Seek);
        }

        // The case the whole rewrite exists for: both clocks advancing together must never produce a
        // seek, however many frames go by.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SteadyPlayback_NeverSeeksAndNeverTouchesPitch()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 0f, 1f);

            for (var i = 1; i <= 600; i++)
            {
                var decision = control.Resolve(dsp + i * Frame, i * Frame, true, 1f, Sync);

                Assert.IsFalse(decision.Seek, $"frame {i}");
                Assert.AreEqual(1f, decision.PitchScale, Epsilon, $"frame {i}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void SteadyPlayback_AtTrackSpeed_FollowsTheClipRate()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 0f, 2f);

            // Twice the rate: one second of audio clock is two seconds of clip.
            for (var i = 1; i <= 120; i++)
            {
                var decision = control.Resolve(dsp + i * Frame, i * Frame * 2f, true, 2f, Sync);

                Assert.IsFalse(decision.Seek, $"frame {i}");
                Assert.AreEqual(1f, decision.PitchScale, Epsilon, $"frame {i}");
            }
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Playing_DriftWithinDeadZone_LeavesPitchAlone()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);

            var decision = control.Resolve(dsp + Frame, 2f + Frame + 0.005f, true, 1f, Sync);

            Assert.IsFalse(decision.Seek);
            Assert.AreEqual(1f, decision.PitchScale, Epsilon);
        }

        // Holds a constant offset between the two clocks for a while and reports what the loop
        // settled on. The offset is applied against the control's OWN estimate, because the anchor
        // moves with it - a fixed number would describe a shrinking error, not a held one.
        private static TrackSyncDecision HoldDrift(ref TrackTimeControl control, double dspTime,
            float offset, float basePitch, int frames)
        {
            var decision = TrackSyncDecision.OfPitch(1f);
            for (var i = 1; i <= frames; i++)
            {
                var dsp = dspTime + i * Frame;
                decision = control.Resolve(dsp, control.EstimateClipTime(dsp) + offset, true, basePitch, Sync);
                Assert.IsFalse(decision.Seek, $"frame {i}");
            }
            return decision;
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Playing_AudioBehind_SpeedsUpWithoutSeeking()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);

            // The level clock sits ahead of where the audio can be by now.
            Assert.Greater(HoldDrift(ref control, dsp, 0.035f, 1f, 120).PitchScale, 1f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Playing_AudioAhead_SlowsDownWithoutSeeking()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);

            Assert.Less(HoldDrift(ref control, dsp, -0.035f, 1f, 120).PitchScale, 1f);
        }

        // Reverse playback walks the clip position DOWN, so catching up forwards means a smaller
        // magnitude - the scale must therefore move the opposite way from the forward case.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Playing_NegativePitch_CorrectionIsMirrored()
        {
            var behindControl = new TrackTimeControl();
            var dsp = Start(ref behindControl, 100d, 5f, -1f);
            Assert.Less(HoldDrift(ref behindControl, dsp, 0.035f, -1f, 120).PitchScale, 1f);

            var aheadControl = new TrackTimeControl();
            Start(ref aheadControl, 100d, 5f, -1f);
            Assert.Greater(HoldDrift(ref aheadControl, dsp, -0.035f, -1f, 120).PitchScale, 1f);
        }

        // The regression this whole design exists for. The audio clock only steps once per buffer
        // (~21ms) while frames are ~16.7ms, so the raw difference swings by a whole buffer even with
        // both clocks in perfect agreement. That must produce neither a seek (heard as the audio
        // stuttering/repeating every few frames) nor any rate change at all - a pitch off 1 puts
        // Unity's resampler in the path, which has its own audible cost.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void BufferQuantizedAudioClock_ProducesNeitherSeekNorWobble()
        {
            const double buffer = 0.021333d; // 1024 samples at 48kHz, Unity's usual default

            var control = new TrackTimeControl();
            control.Resolve(100d, 0f, true, 1f, Sync); // places the position

            for (var i = 1; i <= 600; i++)
            {
                var realTime = i * Frame;
                // What dspTime actually reports: the start of the buffer currently being mixed.
                var dsp = 100d + math.floor(realTime / buffer) * buffer;

                var decision = control.Resolve(dsp, realTime, true, 1f, Sync);

                Assert.IsFalse(decision.Seek, $"frame {i}");
                Assert.AreEqual(1f, decision.PitchScale, Epsilon, $"frame {i}");
            }
        }

        // A scrub or a loop wrap is the only discontinuity that should still cost a hard seek.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Playing_PlayheadJumped_Seeks()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);

            var decision = control.Resolve(dsp + Frame, 9f, true, 1f, Sync);

            Assert.IsTrue(decision.Seek);
            Assert.AreEqual(1f, decision.PitchScale, Epsilon);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Paused_PlayheadNotMoved_DoesNotSeek()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);

            // The pause frame itself: same predicted position, so there is nothing to jump to.
            var decision = control.Resolve(dsp + Frame, 2f, false, 1f, Sync);

            Assert.IsFalse(decision.Seek);
            Assert.AreEqual(1f, decision.PitchScale, Epsilon);
        }

        // The playhead legitimately advances on the pause frame, and at 2x speed on a 30fps display
        // that advance is bigger than the paused epsilon - seeking there is what made every pause
        // audible. Being the play -> pause transition is what rules it out, not the distance.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void PauseTransition_LargePlayheadStep_StillDoesNotSeek()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 2f);

            Assert.IsFalse(control.Resolve(dsp + Frame, 2.066f, false, 2f, Sync).Seek);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Paused_HeldStill_StaysQuietAfterTheTransition()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);
            control.Resolve(dsp + Frame, 2f, false, 1f, Sync); // the pause frame

            Assert.IsFalse(control.Resolve(dsp + 2 * Frame, 2f, false, 1f, Sync).Seek);
        }

        // Frame-by-frame scrubbing is the normal way an author works a timeline, and each step is
        // measured from the previous one - so any threshold bigger than float noise makes every one
        // of them silent, no matter how many they do in a row.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Paused_ScrubbedOneFrameAtATime_SeeksEveryTime()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);
            control.Resolve(dsp + Frame, 2f, false, 1f, Sync); // the pause frame

            var time = 2f;
            for (var i = 0; i < 5; i++)
            {
                time += Frame;
                Assert.IsTrue(control.Resolve(dsp + (2 + i) * Frame, time, false, 1f, Sync).Seek,
                    $"step {i}");
            }
        }

        // A paused source doesn't advance with the audio clock, and a scrub burst can move it
        // anywhere - so resuming must place the position rather than extrapolate to it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Resuming_AfterAPause_Seeks()
        {
            var control = new TrackTimeControl();
            var dsp = Start(ref control, 100d, 2f, 1f);
            control.Resolve(dsp + Frame, 2f, false, 1f, Sync);
            control.Resolve(dsp + 2 * Frame, 2f, false, 1f, Sync);

            Assert.IsTrue(control.Resolve(dsp + 3 * Frame, 2f, true, 1f, Sync).Seek);
        }
    }
}
