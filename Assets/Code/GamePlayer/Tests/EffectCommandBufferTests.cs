using BH.GamePlayer.Models.Effects;
using BH.SDK.Rules;
using NUnit.Framework;

namespace BH.GamePlayer.Tests
{
    /// <summary> Pins the per-frame Simulate budget: the step count a frame may dispatch is bounded,
    /// and bounding it never changes where a graph ends up in time. </summary>
    public class EffectCommandBufferTests
    {
        // Utils

        private static EffectSimulateSegment Segment(float stepDeltaTime, uint stepCount) => new()
        {
            StepDeltaTime = stepDeltaTime,
            StepCount = stepCount,
        };

        // TotalSteps

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TotalSteps_EmptyBuffer_IsZero()
        {
            var buffer = new EffectCommandBuffer();

            Assert.AreEqual(0, buffer.TotalSteps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TotalSteps_SumsEverySegment()
        {
            var buffer = new EffectCommandBuffer();
            buffer.WriteSimulate(0.02f, 4);
            buffer.WriteSimulate(0.08f, 3);

            Assert.AreEqual(7, buffer.TotalSteps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TotalSteps_IgnoresRejectedWrites()
        {
            var buffer = new EffectCommandBuffer();
            buffer.WriteSimulate(0.02f, 0); // zero steps is a no-op
            for (var i = 0; i < EffectCommandBuffer.MaxSegments + 4; i++)
                buffer.WriteSimulate(0.02f, 1);

            Assert.AreEqual(EffectCommandBuffer.MaxSegments, buffer.TotalSteps);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Reset_ClearsTotalSteps()
        {
            var buffer = new EffectCommandBuffer();
            buffer.WriteSimulate(0.02f, 5);
            buffer.Reset();

            Assert.AreEqual(0, buffer.TotalSteps);
        }

        // GetCompression

        [TestCase(0, 256)]
        [TestCase(1, 256)]
        [TestCase(256, 256)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetCompression_WithinBudget_IsOne(int totalSteps, int budget)
        {
            Assert.AreEqual(1f, EffectCommandBuffer.GetCompression(totalSteps, budget));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void GetCompression_OverBudget_IsBudgetShare()
        {
            Assert.AreEqual(0.25f, EffectCommandBuffer.GetCompression(1024, 256), 1e-6f);
        }

        // Compress

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compress_NoCompression_ReturnsSameSegment()
        {
            var segment = Segment(0.02f, 10);
            var result = EffectCommandBuffer.Compress(segment, 1f);

            Assert.AreEqual(segment.StepCount, result.StepCount);
            Assert.AreEqual(segment.StepDeltaTime, result.StepDeltaTime);
        }

        // The whole point of compressing rather than dropping: EffectTimeData.CurrentTime has
        // already moved, so the graph has to arrive at exactly the same place regardless.
        [TestCase(10u, 0.5f)]
        [TestCase(10u, 0.25f)]
        [TestCase(7u, 0.3f)]
        [TestCase(40u, 0.05f)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compress_PreservesDuration(uint stepCount, float compression)
        {
            var segment = Segment(0.02f, stepCount);
            var result = EffectCommandBuffer.Compress(segment, compression);

            Assert.AreEqual(segment.Duration, result.Duration, 1e-5f);
        }

        [TestCase(10u, 0.5f, 5u)]
        [TestCase(10u, 0.25f, 3u)] // 2.5 rounds up - math.round would give 2, it rounds half to even
        [TestCase(4u, 0.5f, 2u)]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compress_ScalesStepCount(uint stepCount, float compression, uint expected)
        {
            var result = EffectCommandBuffer.Compress(Segment(0.02f, stepCount), compression);

            Assert.AreEqual(expected, result.StepCount);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compress_NeverDropsBelowOneStep()
        {
            var result = EffectCommandBuffer.Compress(Segment(0.02f, 10), 0.001f);

            Assert.AreEqual(1u, result.StepCount);
            Assert.AreEqual(0.2f, result.StepDeltaTime, 1e-5f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void Compress_SingleStepSegment_IsUntouched()
        {
            var segment = Segment(0.02f, 1);
            var result = EffectCommandBuffer.Compress(segment, 0.1f);

            Assert.AreEqual(1u, result.StepCount);
            Assert.AreEqual(segment.StepDeltaTime, result.StepDeltaTime);
        }

        /// <summary> EffectsGraphicsSettings.FrameStepBudget's shipped default - the pool's own
        /// per-frame ceiling, which EffectsProvider now reads from settings rather than a constant.
        /// </summary>
        private const int FrameBudget = EffectRules.FrameStepBudget_Default;

        // The worst case the budget exists for: EffectTimeData caps ONE segment at
        // MaxStepsPerSegment, and a slot can queue MaxSegments of them, so the pool's demand scales
        // with the active effect count and nothing below this class bounds it.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void Compression_BoundsWholeFrame_AtTwoHundredEffects()
        {
            const int effectCount = 200;

            var buffer = new EffectCommandBuffer();
            for (var i = 0; i < EffectCommandBuffer.MaxSegments; i++)
                buffer.WriteSimulate(0.02f, EffectTimeData.MaxStepsPerSegment);

            var totalSteps = buffer.TotalSteps * effectCount;
            var compression = EffectCommandBuffer.GetCompression(totalSteps, FrameBudget);

            var compressedTotal = 0;
            for (var i = 0; i < buffer.Count; i++)
                compressedTotal += (int)EffectCommandBuffer.Compress(buffer.GetSegment(i), compression).StepCount;
            compressedTotal *= effectCount;

            Assert.Less(compressedTotal, totalSteps);
            // One step per segment per slot is the floor - the budget cannot go below it, and that
            // is the number worth knowing rather than a bound the budget cannot honour.
            Assert.AreEqual(EffectCommandBuffer.MaxSegments * effectCount, compressedTotal);
        }
    }
}
