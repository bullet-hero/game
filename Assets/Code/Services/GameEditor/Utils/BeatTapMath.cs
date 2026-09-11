using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // A tapped tempo is a line fit, not a pair of taps. Taking the first and last one alone throws
    // away everything in between and lets one late tap decide the tempo; averaging the INTERVALS is
    // the same thing in disguise (the sum telescopes back to last minus first). Least squares over
    // (index, frame) uses every tap and is what makes a hand-tapped 30-second run land within a
    // frame of the real tempo.
    //
    // Lives outside the service for the reason ShapeMeshGraph/KeySelectionGrouping do: logic inside
    // a view or a panel-bound service is untestable in EditMode by construction.

    /// <summary> What a series of taps says about the tempo underneath it. </summary>
    public readonly struct BeatTapFit
    {
        public readonly float Bpm;

        /// <summary> Phase inside <see cref="Span"/>, in fractional frames. </summary>
        public readonly float Offset;

        public readonly FrameSpan Span;

        /// <summary> Average distance between a tap and the beat the fit puts it on, in frames -
        /// how steady the hand was, which is worth showing rather than hiding. </summary>
        public readonly float MeanErrorFrames;

        public BeatTapFit(float bpm, float offset, FrameSpan span, float meanErrorFrames)
        {
            Bpm = bpm;
            Offset = offset;
            Span = span;
            MeanErrorFrames = meanErrorFrames;
        }
    }

    /// <summary> Fits a tempo to a series of tapped frames. </summary>
    public static class BeatTapMath
    {
        /// <summary> Fewest taps that can mean anything at all. Two give a tempo with no evidence
        /// that it is steady; the UI is free to ask for more before it offers to commit. </summary>
        public const int MinTaps = 2;

        /// <summary>
        /// Least-squares fit of frame = start + index * framesPerBeat over every tap. The span runs
        /// from the first tap and covers as many whole beats as there were taps, so a run of N taps
        /// produces a segment holding exactly N of them - the shape "commit what I just tapped"
        /// means, rather than a segment ending half a beat early on the last tap.
        /// </summary>
        public static bool TryFit(IReadOnlyList<float> tapFrames, int framerate, int levelFrameDuration,
            out BeatTapFit fit)
        {
            fit = default;
            if (tapFrames == null || tapFrames.Count < MinTaps) return false;
            if (framerate <= 0 || levelFrameDuration <= 0) return false;

            var count = tapFrames.Count;

            // Indices are 0..count-1, so their mean and variance are closed forms - no second pass.
            var indexMean = (count - 1) * 0.5f;
            var frameMean = 0f;
            for (var i = 0; i < count; i++) frameMean += tapFrames[i];
            frameMean /= count;

            var covariance = 0f;
            var variance = 0f;
            for (var i = 0; i < count; i++)
            {
                var indexDelta = i - indexMean;
                covariance += indexDelta * (tapFrames[i] - frameMean);
                variance += indexDelta * indexDelta;
            }
            if (variance <= 0f) return false;

            var framesPerBeat = covariance / variance;
            if (!(framesPerBeat > 0f)) return false; // NaN-safe: taps must move forward in time

            var bpm = 60f * framerate / framesPerBeat;
            if (bpm < LevelRules.MinBpm || bpm > LevelRules.MaxBpm) return false;

            var firstBeat = frameMean - framesPerBeat * indexMean;

            var error = 0f;
            for (var i = 0; i < count; i++)
                error += math.abs(tapFrames[i] - (firstBeat + framesPerBeat * i));
            error /= count;

            // A TAP IS AN ELAPSED DISTANCE, NOT A FRAME NUMBER. BeatTapService records
            // `timeLevel * framerate`, which counts from zero however the timeline is numbered, so
            // the origin goes back on here - and comes back off when the phase is measured against
            // the span's own start, which IS a frame number.
            var startFrame = (int)math.floor(firstBeat) + FrameRules.MinFrame;
            if (startFrame < FrameRules.MinFrame) startFrame = FrameRules.MinFrame;

            var endFrame = (int)math.round(firstBeat + framesPerBeat * count) + FrameRules.MinFrame;
            var levelEnd = FrameRules.EndBoundaryOf(levelFrameDuration);
            if (endFrame > levelEnd) endFrame = levelEnd;
            if (endFrame <= startFrame) return false;

            fit = new BeatTapFit(bpm, firstBeat - (startFrame - FrameRules.MinFrame),
                FrameSpan.FromBounds(startFrame, endFrame), error);
            return true;
        }

        /// <summary>
        /// Tempo alone, for the live readout while the author is still tapping - the same fit without
        /// committing to a span.
        /// </summary>
        public static bool TryFitBpm(IReadOnlyList<float> tapFrames, int framerate, out float bpm)
        {
            bpm = 0f;
            if (tapFrames == null || tapFrames.Count < MinTaps || framerate <= 0) return false;

            var count = tapFrames.Count;
            var indexMean = (count - 1) * 0.5f;
            var frameMean = 0f;
            for (var i = 0; i < count; i++) frameMean += tapFrames[i];
            frameMean /= count;

            var covariance = 0f;
            var variance = 0f;
            for (var i = 0; i < count; i++)
            {
                var indexDelta = i - indexMean;
                covariance += indexDelta * (tapFrames[i] - frameMean);
                variance += indexDelta * indexDelta;
            }
            if (variance <= 0f) return false;

            var framesPerBeat = covariance / variance;
            if (!(framesPerBeat > 0f)) return false;

            bpm = 60f * framerate / framesPerBeat;
            return bpm >= LevelRules.MinBpm && bpm <= LevelRules.MaxBpm;
        }

        /// <summary>
        /// Re-phases an existing segment onto a tap series without touching its span - what the
        /// inspector's tapper does: the section is already marked out, only the tempo underneath it
        /// is being corrected.
        /// </summary>
        public static bool TryFitInto(IReadOnlyList<float> tapFrames, int framerate, in FrameSpan span,
            out float bpm, out float offset)
        {
            offset = 0f;
            if (!TryFitBpm(tapFrames, framerate, out bpm)) return false;

            var count = tapFrames.Count;
            var indexMean = (count - 1) * 0.5f;
            var frameMean = 0f;
            for (var i = 0; i < count; i++) frameMean += tapFrames[i];
            frameMean /= count;

            var framesPerBeat = BeatMath.FramesPerBeat(bpm, framerate);
            var firstBeat = frameMean - framesPerBeat * indexMean;

            // The taps can sit anywhere - before the segment, inside it, past its end - so the phase
            // is folded back into a single beat rather than kept as a raw distance.
            offset = BeatMath.NormalizeOffset(
                firstBeat - (span.StartFrame - FrameRules.MinFrame), framesPerBeat);
            return true;
        }
    }
}
