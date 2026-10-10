using System.Collections.Generic;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils;
using Unity.Mathematics;

namespace BH.Services.GameEditor.Utils
{
    // A tapped tempo is a least-squares fit over (index, frame): first-vs-last lets one late tap decide, and
    // averaging the intervals telescopes to last minus first. Outside the service so EditMode can test it.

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

        /// <summary> Least-squares fit of frame = start + index * framesPerBeat over every tap. The span
        /// starts at the first tap and covers as many whole beats as taps, so N taps give a segment holding
        /// N. </summary>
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

            // A tap is an elapsed DISTANCE, not a frame number: BeatTapService records timeLevel * framerate
            // (from zero), so the origin goes back on here and off again when the phase is measured.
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

        /// <summary> Re-phases an existing segment onto a tap series without touching its span (the
        /// inspector's tapper): the section is already marked out, only the tempo under it is corrected.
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
