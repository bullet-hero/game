using BH.Core.Models;
using BH.GamePlayer.Models.Effects;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    public class EffectTimeDataTests
    {
        private const float Dt = 0.05f;
        private const float Scrub = 0.5f;

        /// <summary> EffectsGraphicsSettings.ReplayStepBudget's shipped default - what these fixtures
        /// pin the behaviour at. </summary>
        private const uint ReplayBudget = EffectRules.ReplayStepBudget_Default;

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CommandBuffer_SixSegments_AllStored()
        {
            var buffer = new EffectCommandBuffer();
            for (var index = 0; index < 6; index++)
                buffer.WriteSimulate(Dt * (index + 1), (uint)(index + 1));

            Assert.AreEqual(6, buffer.Count);
            Assert.AreEqual(Dt * 6, buffer.GetSegment(5).StepDeltaTime, 1e-5f);
            Assert.AreEqual(6u, buffer.GetSegment(5).StepCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void CommandBuffer_Default_HasNoStop()
        {
            var buffer = new EffectCommandBuffer();
            buffer.WriteSimulate(Dt, 1);

            Assert.IsFalse(buffer.HasStop);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Backward_TailIsAlwaysExactStep()
        {
            var buffer = Simulate(8f, 4f);
            var tail = buffer.GetSegment(buffer.Count - 1);

            Assert.AreEqual(Dt, tail.StepDeltaTime, 1e-5f);
            Assert.AreEqual(Scrub, tail.StepDeltaTime * tail.StepCount, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Backward_CoversWholeTime()
        {
            var buffer = Simulate(8f, 4f);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(4f, GetTotalTime(buffer), 1e-3f);
        }

        // The whole point of quantizing the head: two neighbouring scrub targets have to share it,
        // otherwise every frame of a backward scrub is a different simulation and the particles
        // reshuffle - which is the bug this test pins.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_NeighbourTargets_ShareHeadStep()
        {
            var first = Simulate(8f, 4f);
            var second = Simulate(8f, 4f - Dt);

            Assert.AreEqual(first.GetSegment(0).StepDeltaTime, second.GetSegment(0).StepDeltaTime, 1e-6f);
            Assert.AreEqual(first.GetSegment(0).StepCount, second.GetSegment(0).StepCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_HeadStaysInsideStepBudget()
        {
            var buffer = Simulate(120f, 100f);

            var headSteps = 0u;
            for (var index = 0; index < buffer.Count - 1; index++)
                headSteps += buffer.GetSegment(index).StepCount;

            // A backward scrub replays from an empty graph, so it runs on the replay budget - the
            // playback one turned every one of its steps into a visible spawn packet.
            Assert.LessOrEqual(headSteps, ReplayBudget + 1u);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_LongDistance_TailStillExact()
        {
            var buffer = Simulate(120f, 100f);
            var tail = buffer.GetSegment(buffer.Count - 1);

            Assert.AreEqual(Dt, tail.StepDeltaTime, 1e-5f);
            Assert.AreEqual(100f, GetTotalTime(buffer), 1e-2f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Forward_ShortMove_NoReinit_ExactStepOnly()
        {
            var buffer = Simulate(4f, 4.2f);

            Assert.IsFalse(buffer.SendReinit);
            Assert.AreEqual(1, buffer.Count);
            Assert.AreEqual(Dt, buffer.GetSegment(0).StepDeltaTime, 1e-5f);
            Assert.AreEqual(4u, buffer.GetSegment(0).StepCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Forward_SameTime_WritesNothing()
        {
            var buffer = Simulate(4f, 4f);

            Assert.IsFalse(buffer.SendReinit);
            Assert.AreEqual(0, buffer.Count);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_WithStop_StopIsQueued()
        {
            var buffer = Simulate(8f, 4f, hasStop: true, stopTime: 2f);

            Assert.IsTrue(buffer.HasStop);
            Assert.AreEqual(4f, GetTotalTime(buffer), 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void ForceResimulate_SameTime_StillReplaysFromZero()
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = 4f, ForceResimulate = true };
            var controlData = new EffectControlData { LocalTime = 4f };
            var frameData = new FrameData(4f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(4f, GetTotalTime(buffer), 1e-3f);
            Assert.IsFalse(timeData.ForceResimulate);
        }

        // A step is a GPU compute dispatch inside the current frame, so the count is a workload and
        // has to stay bounded by a constant - not by maxScrubTime / targetDeltaTime, which is 10 at
        // the 0.05 step this fixture uses and 60 on a 120 Hz screen. Unbounded it feeds back on
        // itself (longer frame -> longer distance -> more dispatches -> longer frame) and takes the
        // device down; these two pin the ceiling at both ends of the range.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Simulate_LongCatchUpAtScreenStep_StaysWithinStepBudget()
        {
            var timeData = new EffectTimeData(1f / 120f, Scrub, ReplayBudget);
            var controlData = new EffectControlData { LocalTime = 30f };
            var frameData = new FrameData(30f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            for (var index = 0; index < buffer.Count; index++)
            {
                Assert.LessOrEqual(buffer.GetSegment(index).StepCount, ReplayBudget,
                    $"Segment {index} queues more dispatches than the per-segment ceiling");
            }
            Assert.AreEqual(30f, GetTotalTime(buffer), 1e-2f,
                "Capping the step COUNT must not change the time span covered");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Simulate_OneOrdinaryFrame_IsNotCapped()
        {
            var buffer = Simulate(1f, 1f + Dt * 2f);

            Assert.AreEqual(Dt * 2f, GetTotalTime(buffer), 1e-3f);
            for (var index = 0; index < buffer.Count; index++)
                Assert.AreEqual(Dt, buffer.GetSegment(index).StepDeltaTime, 1e-5f,
                    "An ordinary forward step must keep the real step size");
        }

        // Everything below pins the replay WINDOW: a replay covers the last LifetimeMax seconds, not
        // the playhead's whole travel. Coarse steps are what collapse a spawn stream into same-age
        // packets (VFX Graph spawns one step's worth of particles at one age), and before this the
        // step grew with the playhead - so the same edit looked progressively less like playback the
        // deeper into the level it was made. LifetimeMax = 0 still means "unknown" and replays
        // everything, which is what every fixture above relies on.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resimulate_Looping_CoversLifetimeWindowNotWholeHistory()
        {
            var buffer = Resimulate(20f, lifetimeMax: 2f, loop: true, out var timeData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(2f + Dt, GetTotalTime(buffer), 1e-2f);
            Assert.AreEqual(20f, timeData.CurrentTime, 1e-3f,
                "The slot still believes it is at the playhead - only the simulated span shrank");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resimulate_Looping_WholeWindowRunsAtExactStep()
        {
            var buffer = Resimulate(20f, lifetimeMax: 2f, loop: true, out _);

            for (var index = 0; index < buffer.Count; index++)
                Assert.AreEqual(Dt, buffer.GetSegment(index).StepDeltaTime, 1e-5f,
                    $"Segment {index} is coarser than playback - the packet-spawn bug is back");
        }

        // A one-shot graph is a single burst at zero (the asset's Loop parameter gates
        // VFXSpawnerConstantRate directly and VFXSpawnerBurst through a LogicalNot), so past its own
        // lifetime there is provably nothing on screen - and simulating to prove it costs dispatches.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resimulate_OneShotPastItsLifetime_SimulatesNothing()
        {
            var buffer = Resimulate(20f, lifetimeMax: 2f, loop: false, out var timeData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(0, buffer.Count);
            Assert.AreEqual(20f, timeData.CurrentTime, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Resimulate_HistoryShorterThanWindow_StillReplaysFromZero()
        {
            var buffer = Resimulate(1.5f, lifetimeMax: 2f, loop: false, out _);

            Assert.AreEqual(1.5f, GetTotalTime(buffer), 1e-2f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resimulate_UnknownLifetime_KeepsFullReplay()
        {
            var buffer = Resimulate(20f, lifetimeMax: 0f, loop: true, out _);

            Assert.AreEqual(20f, GetTotalTime(buffer), 1e-2f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Resimulate_StopBeforeWindow_QueuesStopAndNothingElse()
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = 20f, ForceResimulate = true };
            var controlData = new EffectControlData
            {
                LocalTime = 20f,
                HasStopLocalTime = true,
                StopLocalTime = 5f,
                LifetimeMax = 2f,
                Loop = true,
            };
            var frameData = new FrameData(20f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsTrue(buffer.HasStop);
            Assert.AreEqual(0, buffer.Count, "Nothing spawns after the stop, and the window is a lifetime long");
            Assert.AreEqual(20f, timeData.CurrentTime, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_Looping_CoversLifetimeWindow()
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = 30f };
            var controlData = new EffectControlData { LocalTime = 20f, LifetimeMax = 2f, Loop = true };
            var frameData = new FrameData(20f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(2f + Dt, GetTotalTime(buffer), 1e-2f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Forward_JumpBeyondLifetime_ReplaysInsteadOfWalking()
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = 4f };
            var controlData = new EffectControlData { LocalTime = 30f, LifetimeMax = 2f, Loop = true };
            var frameData = new FrameData(30f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(2f + Dt, GetTotalTime(buffer), 1e-2f);
            Assert.AreEqual(30f, timeData.CurrentTime, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Forward_ShortMoveInsideLifetime_KeepsWalking()
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = 4f };
            var controlData = new EffectControlData { LocalTime = 4.2f, LifetimeMax = 2f, Loop = true };
            var frameData = new FrameData(4.2f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsFalse(buffer.SendReinit, "An ordinary forward move must never restart the graph");
            Assert.AreEqual(0.2f, GetTotalTime(buffer), 1e-3f);
        }

        // The shipped effect settings are Fixed 50 Hz, i.e. a 0.02s step - not the 0.05 the rest of
        // this fixture uses - and that is the configuration the segmentation was reported in: the
        // playback budget of 10 spread a 1s replay over ten 0.08s steps, one visible packet each.
        // Both cases below are a graph rebuilt from an empty state, so both must run at the real step.

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Backward_AtShippedStep_ReplaysWithoutCoarseSteps()
        {
            const float step = 1f / 50f;
            var timeData = new EffectTimeData(step, Scrub, ReplayBudget) { CurrentTime = 1f };
            var controlData = new EffectControlData { LocalTime = 0.98f, LifetimeMax = 3f, Loop = true };
            var frameData = new FrameData(0.98f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            for (var index = 0; index < buffer.Count; index++)
                Assert.AreEqual(step, buffer.GetSegment(index).StepDeltaTime, 1e-5f,
                    $"Segment {index} is a coarse spawn packet");
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Normal)]
        public void Forward_FromResetSlot_CatchesUpAtExactStep()
        {
            const float step = 1f / 50f;
            var timeData = new EffectTimeData(step, Scrub, ReplayBudget); // CurrentTime = 0, as after AcquireSlot
            var controlData = new EffectControlData { LocalTime = 1f, LifetimeMax = 3f, Loop = true };
            var frameData = new FrameData(1f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsFalse(buffer.SendReinit, "The slot was already reinited when it was acquired");
            for (var index = 0; index < buffer.Count; index++)
                Assert.AreEqual(step, buffer.GetSegment(index).StepDeltaTime, 1e-5f,
                    $"Segment {index} is a coarse spawn packet");
        }

        private static EffectCommandBuffer Resimulate(float localTime, float lifetimeMax, bool loop,
            out EffectTimeData timeData)
        {
            timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = localTime, ForceResimulate = true };
            var controlData = new EffectControlData
            {
                LocalTime = localTime,
                LifetimeMax = lifetimeMax,
                Loop = loop,
            };
            var frameData = new FrameData(localTime, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);
            return buffer;
        }
        private static EffectCommandBuffer Simulate(float from, float to, bool hasStop = false, float stopTime = 0f)
        {
            var timeData = new EffectTimeData(Dt, Scrub, ReplayBudget) { CurrentTime = from };
            var controlData = new EffectControlData
            {
                LocalTime = to,
                HasStopLocalTime = hasStop,
                StopLocalTime = stopTime,
            };
            var frameData = new FrameData(to, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);
            return buffer;
        }
        private static float GetTotalTime(in EffectCommandBuffer buffer)
        {
            var total = 0f;
            for (var index = 0; index < buffer.Count; index++)
            {
                var segment = buffer.GetSegment(index);
                total += segment.StepDeltaTime * segment.StepCount;
            }
            return total;
        }
    }
}
