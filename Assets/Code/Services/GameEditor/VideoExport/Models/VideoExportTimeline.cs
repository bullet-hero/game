using System;
using BH.SDK.Rules;

namespace BH.Services.GameEditor.VideoExport.Models
{
    // DOUBLE INSIDE, float only where it is written into PlayData. Output frame k sits at
    // T0 + k / outFps, computed from k every time rather than accumulated, so frame 10 000 of a long
    // level is exactly where frame 0 says it is.
    //
    // The level's own Settings.Fps is NOT a rendering rate - it only says how the timeline is cut
    // into frames - so the output rate is independent of it and the two only meet in StartTime and
    // EndTime. The frame-to-time formula is FrameUtils.ToTime's, restated in double because ToTime
    // asserts a valid FRAME and the end boundary of a full-length timeline is one past the last.

    /// <summary> Where every output frame of an export sits in level time, pre-roll included. </summary>
    public readonly struct VideoExportTimeline
    {
        private const double Epsilon = 1e-6;

        public VideoExportTimeline(int startFrame, int endBoundary, int levelFps, int outFps, double prerollSeconds)
        {
            if (levelFps <= 0) throw new ArgumentOutOfRangeException(nameof(levelFps));
            if (outFps <= 0) throw new ArgumentOutOfRangeException(nameof(outFps));
            if (endBoundary <= startFrame) throw new ArgumentOutOfRangeException(nameof(endBoundary));

            OutFps = outFps;
            StartTime = TimeOfFrame(startFrame, levelFps);
            EndTime = TimeOfFrame(endBoundary, levelFps);
            FrameCount = Math.Max(1, (int)Math.Ceiling((EndTime - StartTime) * outFps - Epsilon));
            PrerollTime = Math.Max(0d, Math.Min(prerollSeconds, StartTime));
            PrerollFrames = (int)Math.Ceiling(PrerollTime * outFps - Epsilon);
        }

        /// <summary> The output framerate. </summary>
        public int OutFps { get; }

        /// <summary> T0 - level time of output frame 0. </summary>
        public double StartTime { get; }

        /// <summary> T1 - level time of the end boundary; no output frame reaches it. </summary>
        public double EndTime { get; }

        /// <summary> N - how many frames are captured. </summary>
        public int FrameCount { get; }

        /// <summary> How long is rendered before T0 without being captured - never before the
        /// timeline's own start. </summary>
        public double PrerollTime { get; }

        /// <summary> The pre-roll in output frames; capture index -PrerollFrames is the first rendered. </summary>
        public int PrerollFrames { get; }

        /// <summary> T1 - T0. </summary>
        public double Seconds => EndTime - StartTime;

        /// <summary> Level time of output frame <paramref name="k"/>, valid for k in
        /// [-PrerollFrames, FrameCount]. Pre-roll frames never go below zero. </summary>
        public double TimeOf(int k) => Math.Max(0d, StartTime + (double)k / OutFps);

        /// <summary> Level time of simulation step <paramref name="n"/> when every output frame is
        /// split into <paramref name="substeps"/>: step <c>k * substeps</c> is output frame k. </summary>
        public double SubstepTimeOf(long n, int substeps) =>
            Math.Max(0d, StartTime + (double)n / ((double)OutFps * Math.Max(1, substeps)));

        private static double TimeOfFrame(int frame, int levelFps) =>
            (double)(frame - FrameRules.MinFrame) / levelFps;
    }
}
