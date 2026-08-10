using BH.Core.Models;
using BH.GamePlayer.Models.Effects;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    public class EffectTimeDataTests
    {
        private const float Dt = 0.05f;
        private const float Scrub = 0.5f;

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

            Assert.LessOrEqual(headSteps, (uint)(Scrub / Dt) + 1u);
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
            var timeData = new EffectTimeData(Dt, Scrub) { CurrentTime = 4f, ForceResimulate = true };
            var controlData = new EffectControlData { LocalTime = 4f };
            var frameData = new FrameData(4f, false, 1f, default);
            var buffer = new EffectCommandBuffer();

            timeData.WriteSimulate(ref controlData, ref buffer, ref frameData);

            Assert.IsTrue(buffer.SendReinit);
            Assert.AreEqual(4f, GetTotalTime(buffer), 1e-3f);
            Assert.IsFalse(timeData.ForceResimulate);
        }

        private static EffectCommandBuffer Simulate(float from, float to, bool hasStop = false, float stopTime = 0f)
        {
            var timeData = new EffectTimeData(Dt, Scrub) { CurrentTime = from };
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
