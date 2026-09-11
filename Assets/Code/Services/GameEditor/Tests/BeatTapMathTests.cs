using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Utils;
using BH.Services.GameEditor.Utils;
using NUnit.Framework;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.Tests
{
    /// <summary>
    /// The tap-tempo fit. Everything here is in level frames, since that is what a tap is recorded
    /// as - the playhead's position, fraction included.
    /// </summary>
    [TestFixture]
    public class BeatTapMathTests
    {
        private const int Framerate = 60;
        private const int LevelFrames = 100_000;

        private static List<float> Taps(float first, float step, int count)
        {
            var taps = new List<float>(count);
            for (var i = 0; i < count; i++) taps.Add(first + step * i);
            return taps;
        }

        #region TryFit

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_EvenTaps_RecoversTempoAndPhase()
        {
            // A beat every 30 frames at 60 fps is 120 BPM; starting at 10.5 leaves half a frame of
            // phase, which is exactly the part a whole-frame offset would have thrown away.
            var fit = Fit(Taps(10.5f, 30f, 8));

            Assert.AreEqual(120f, fit.Bpm, 1e-3f);
            Assert.AreEqual(FrameRules.MinFrame + 10, fit.Span.StartFrame);
            Assert.AreEqual(0.5f, fit.Offset, 1e-3f);
            Assert.AreEqual(0f, fit.MeanErrorFrames, 1e-3f);
        }

        // The span covers as many beats as there were taps, so committing N taps produces a segment
        // holding exactly N of them rather than one ending on the last tap.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_SpanCoversOneBeatPerTap()
        {
            var fit = Fit(Taps(0f, 30f, 4));

            Assert.AreEqual(FrameRules.MinFrame, fit.Span.StartFrame);
            Assert.AreEqual(FrameRules.MinFrame + 120, fit.Span.EndFrame);

            var beats = new List<int>();
            BeatMath.CollectSegment(new SDK.Models.Events.BeatSegment(fit.Span, fit.Bpm, fit.Offset, 4,
                string.Empty, new SDK.Models.Values.Color4Value()), Framerate, 1,
                FrameRules.MinFrame, FrameRules.EndBoundaryOf(LevelFrames), beats);
            Assert.AreEqual(4, beats.Count);
        }

        // The whole reason this is a least-squares fit and not "last minus first over count": every
        // tap contributes, so a shaky hand averages out instead of letting the two end taps decide.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.Easy)]
        public void TryFit_JitteredTaps_StaysCloseToTheRealTempo()
        {
            var taps = Taps(0f, 30f, 16);
            var jitter = new[] { 1.4f, -1.1f, 0.9f, -1.3f, 1.2f, -0.8f, 1.1f, -1.4f,
                                 0.7f, -1.2f, 1.3f, -0.9f, 1.0f, -1.1f, 0.8f, -1.3f };
            for (var i = 0; i < taps.Count; i++) taps[i] += jitter[i];

            var fit = Fit(taps);

            Assert.AreEqual(120f, fit.Bpm, 2f);
            Assert.Greater(fit.MeanErrorFrames, 0f); // a shaky hand is reported, not hidden
            Assert.Less(fit.MeanErrorFrames, 2f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_TooFewTaps_Fails()
        {
            Assert.IsFalse(BeatTapMath.TryFit(new List<float> { 10f }, Framerate, LevelFrames, out _));
            Assert.IsFalse(BeatTapMath.TryFit(new List<float>(), Framerate, LevelFrames, out _));
            Assert.IsFalse(BeatTapMath.TryFit(null, Framerate, LevelFrames, out _));
        }

        // Taps that don't move forward describe no tempo at all - a stuck key, or a level paused
        // under the finger.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_NonAdvancingTaps_Fails()
        {
            Assert.IsFalse(BeatTapMath.TryFit(new List<float> { 30f, 30f, 30f }, Framerate, LevelFrames, out _));
            Assert.IsFalse(BeatTapMath.TryFit(new List<float> { 90f, 60f, 30f }, Framerate, LevelFrames, out _));
        }

        // 3600 BPM is past LevelRules.MaxBpm - a double-tap is not a tempo.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_ImpossiblyFastTaps_Fails()
        {
            Assert.IsFalse(BeatTapMath.TryFit(Taps(0f, 0.5f, 4), Framerate, LevelFrames, out _));
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFit_ClampsSpanToTheLevelEnd()
        {
            Assert.IsTrue(BeatTapMath.TryFit(Taps(900f, 30f, 8), Framerate, 1000, out var fit));

            // The clamp is the level's end BOUNDARY - the exclusive number one past its last frame -
            // not its length, which as a count is that last frame's own number.
            Assert.AreEqual(FrameRules.EndBoundaryOf(1000), fit.Span.EndFrame);
        }

        #endregion

        #region TryFitInto

        // The inspector's tapper re-phases a segment that already exists: the span is the author's,
        // only the tempo underneath it is being corrected.
        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFitInto_KeepsSpan_AndFoldsPhaseIntoOneBeat()
        {
            var span = FrameSpan.FromBounds(0, 600);

            // Taps far past the segment's start still describe the same grid - the phase comes back
            // as a number inside one beat rather than as the raw distance.
            Assert.IsTrue(BeatTapMath.TryFitInto(Taps(310f, 30f, 6), Framerate, span, out var bpm, out var offset));

            Assert.AreEqual(120f, bpm, 1e-3f);
            Assert.AreEqual(10f, offset, 1e-3f);
        }

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFitInto_TooFewTaps_Fails()
        {
            var span = FrameSpan.FromBounds(0, 600);
            Assert.IsFalse(BeatTapMath.TryFitInto(new List<float> { 5f }, Framerate, span, out _, out _));
        }

        #endregion

        [Test]
        [Author(Metadata.Author.Vertoker)]
        [Category(Metadata.Category.Self)]
        [Category(Metadata.Category.VeryEasy)]
        public void TryFitBpm_MatchesTryFit()
        {
            var taps = Taps(3f, 24f, 5);

            Assert.IsTrue(BeatTapMath.TryFitBpm(taps, Framerate, out var bpm));
            Assert.AreEqual(Fit(taps).Bpm, bpm, 1e-3f);
        }

        private static BeatTapFit Fit(List<float> taps)
        {
            Assert.IsTrue(BeatTapMath.TryFit(taps, Framerate, LevelFrames, out var fit), "fit failed");
            return fit;
        }
    }
}
