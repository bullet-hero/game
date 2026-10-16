using System;
using System.Collections.Generic;
using BH.Core.Models;
using BH.SDK.Models;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;

namespace BH.Services.Shared.Performance
{
    /// <summary> One level's demand being measured: the counts are in, the area samples are taken a slice at
    /// a time by <see cref="LevelDemandAnalyzer.Step"/>. </summary>
    public sealed class DemandMeasurement
    {
        private readonly double[] _transparent;
        private readonly double[] _opaque;
        private readonly int[] _samples;

        internal DemandMeasurement(Level level, List<float[]> windows, TimeData inframe)
        {
            Level = level;
            Windows = windows;
            Inframe = inframe;
            Fps = level.Settings.Fps;
            FrameDuration = level.Settings.FrameDuration;

            _transparent = new double[windows.Count];
            _opaque = new double[windows.Count];
            _samples = new int[windows.Count];

            var duration = Fps > 0 ? (double)FrameDuration / Fps : 0d;
            SampleCount = windows.Count == 0 || Fps <= 0
                ? 0
                : Math.Max(0, (int)Math.Ceiling(duration * PerformanceRules.AreaSamplesPerSecond - 0.5d));
            if (SampleCount == 0) Finish();
        }

        /// <summary> The level being measured. </summary>
        public Level Level { get; }

        /// <summary> Every window, unreduced; the area dimensions are filled in once it is done. </summary>
        public List<float[]> Windows { get; }

        /// <summary> The level's frame rate when it began; a level whose timing moved since is another level.
        /// </summary>
        public int Fps { get; }

        /// <summary> The level's length in frames when it began. </summary>
        public int FrameDuration { get; }

        /// <summary> How many frames the area is sampled on. </summary>
        public int SampleCount { get; }

        /// <summary> How many of them are taken. </summary>
        public int NextSample { get; internal set; }

        /// <summary> Whether every sample is in and the windows are complete. </summary>
        public bool IsDone => NextSample >= SampleCount;

        internal TimeData Inframe { get; }

        private bool _finished;

        internal void Add(double time, double transparentArea, double opaqueArea)
        {
            var first = Math.Max(0,
                (int)Math.Ceiling((time - PerformanceRules.WindowSeconds) / PerformanceRules.WindowHopSeconds));
            var last = Math.Min(Windows.Count - 1, (int)Math.Floor(time / PerformanceRules.WindowHopSeconds));
            for (var w = first; w <= last; w++)
            {
                var (start, end) = DemandWindows.Bounds(w);
                if (time < start || time >= end) continue;

                _transparent[w] += transparentArea;
                _opaque[w] += opaqueArea;
                _samples[w]++;
            }
        }

        internal void Finish()
        {
            if (_finished) return;
            _finished = true;

            for (var w = 0; w < Windows.Count; w++)
            {
                if (_samples[w] == 0) continue;
                Windows[w][(int)DemandDimension.TransparentArea] = (float)(_transparent[w] / _samples[w]);
                Windows[w][(int)DemandDimension.OpaqueArea] = (float)(_opaque[w] / _samples[w]);
            }
        }
    }
}
