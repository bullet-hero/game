using System.Collections.Generic;
using BH.SDK.Generators.Performance;
using BH.SDK.Models.Enums.Meta;

namespace BH.Services.Root.Services
{
    /// <summary> The part of the stress test running now. </summary>
    public enum BenchmarkStage : byte
    {
        EmptyLevel = 0,
        Sweep = 1,
        ThermalCheck = 2,
        Mixes = 3,
        AntiAliasing = 4,
        Saving = 5,
    }

    /// <summary> What the stress level playing now is doing. </summary>
    public enum BenchmarkPhase : byte
    {
        Loading = 0,
        WarmingUp = 1,
        Sampling = 2,
    }

    /// <summary> How one check of the stress test came out. </summary>
    public enum BenchmarkVerdict : byte
    {
        Pass = 0,
        Fail = 1,

        /// <summary> Rose less than the noise floor, so there was nothing to judge; it passes. </summary>
        Flat = 2,

        NotMeasured = 3,
    }

    /// <summary> What one <see cref="BenchmarkResultLine"/> reports. </summary>
    public enum BenchmarkResultKind : byte
    {
        /// <summary> The empty level: CPU and GPU milliseconds. </summary>
        Base = 0,

        /// <summary> One sweep: its R² and its rise in milliseconds. </summary>
        Sweep = 1,

        /// <summary> The thermal check: the drift. </summary>
        Drift = 2,

        /// <summary> One mixed level: the prediction's relative error. </summary>
        Mix = 3,

        /// <summary> The anti-aliasing area factors. </summary>
        AreaFactors = 4,

        /// <summary> The whole profile: trusted or not. </summary>
        Profile = 5,
    }

    /// <summary> One finished check, for the overlay to word. <see cref="First"/> and <see cref="Second"/>
    /// mean what <see cref="Kind"/> says. </summary>
    public readonly struct BenchmarkResultLine
    {
        public readonly BenchmarkResultKind Kind;
        public readonly DemandDimension Dimension;
        public readonly int Index;
        public readonly double First;
        public readonly double Second;
        public readonly BenchmarkVerdict Verdict;
        public readonly float[] Factors;

        public BenchmarkResultLine(BenchmarkResultKind kind, BenchmarkVerdict verdict, double first = 0d,
            double second = 0d, DemandDimension dimension = default, int index = 0, float[] factors = null)
        {
            Kind = kind;
            Verdict = verdict;
            First = first;
            Second = second;
            Dimension = dimension;
            Index = index;
            Factors = factors;
        }
    }

    /// <summary> What the stress test is doing and what it has found so far, for the overlay that shows it.
    /// Main thread; rewritten in place as the run moves, so a reader polls it. </summary>
    public sealed class BenchmarkStatus
    {
        public BenchmarkStage Stage { get; internal set; }

        /// <summary> The sweep running now, from one, with <see cref="Dimension"/>; read under
        /// <see cref="BenchmarkStage.Sweep"/>. </summary>
        public int Sweep { get; internal set; }

        public int Sweeps { get; internal set; }
        public DemandDimension Dimension { get; internal set; }

        /// <summary> Stress levels played so far, the current one included. </summary>
        public int Step { get; internal set; }

        /// <summary> Stress levels the run plans to play; an early stop leaves some unplayed. </summary>
        public int Steps { get; internal set; }

        /// <summary> What the stress level playing now loads; several parts for a mixed level. </summary>
        public List<StressPart> Point { get; } = new();

        public BenchmarkPhase Phase { get; internal set; }

        /// <summary> Frames of the current phase played so far. </summary>
        public int Frame { get; internal set; }

        /// <summary> The most frames the current phase plays; fewer when time runs short. </summary>
        public int Frames { get; internal set; }

        /// <summary> How long the current stress level took to generate and load. </summary>
        public double LoadMs { get; internal set; }

        /// <summary> The last measured stress level, with its median frame times. </summary>
        public List<StressPart> LastPoint { get; } = new();

        public double LastCpuMs { get; internal set; }
        public double LastGpuMs { get; internal set; }

        public int TargetFps { get; internal set; }
        public double BudgetMs { get; internal set; }

        /// <summary> Whether the device reports GPU time; without it every millisecond is the CPU's.
        /// </summary>
        public bool GpuTiming { get; internal set; }

        public double ElapsedSeconds { get; internal set; }
        public double LimitSeconds { get; internal set; }

        /// <summary> One line per finished check, in the order they finished. </summary>
        public List<BenchmarkResultLine> Results { get; } = new();

        internal void Reset(int sweeps, double limitSeconds)
        {
            Stage = BenchmarkStage.EmptyLevel;
            Phase = BenchmarkPhase.Loading;
            Sweep = Step = Steps = Frame = Frames = TargetFps = 0;
            Sweeps = sweeps;
            Dimension = default;
            LoadMs = LastCpuMs = LastGpuMs = BudgetMs = ElapsedSeconds = 0d;
            GpuTiming = false;
            LimitSeconds = limitSeconds;
            Point.Clear();
            LastPoint.Clear();
            Results.Clear();
        }
    }
}