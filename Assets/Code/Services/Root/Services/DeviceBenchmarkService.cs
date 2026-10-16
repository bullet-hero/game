using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK;
using BH.SDK.Generators.Performance;
using BH.SDK.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.Meta;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Performance;
using BH.Services.Shared.Progress;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Services
{
    /// <summary> How a stress test ended. </summary>
    public enum BenchmarkResult : byte
    {
        /// <summary> Measured and written; the profile may still be untrusted. </summary>
        Done = 0,

        /// <summary> Something else holds the busy slot. </summary>
        Busy = 1,

        /// <summary> A level is open that does not yield, an editor or a run. </summary>
        LevelOpen = 2,

        /// <summary> Cancelled before it finished; nothing was written. </summary>
        Cancelled = 3,

        /// <summary> Failed on an exception; nothing was written. </summary>
        Failed = 4,

        /// <summary> Passed <see cref="DeviceBenchmarkService.MaxRunSeconds"/>; nothing was written.
        /// </summary>
        TimedOut = 5,
    }

    // The procedure is the spec's (Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC_COMPLETED.md, "The stress test");
    // why it is shaped this way: Docs/Architecture/PERFORMANCE_RATING.md. Every sweep's raw points go to the
    // log.

    /// <summary> Measures this device: plays every stress level through the real player, fits milliseconds
    /// per unit of each demand dimension, and writes the profile. Main thread; one run at a time. </summary>
    public sealed class DeviceBenchmarkService : IDisposable
    {
        /// <summary> The hard limit of one run; past it the run stops and writes nothing. </summary>
        public const double MaxRunSeconds = 60d;

        // Paced to TargetSeconds: each stress level gets the time left over the levels left, never fewer than
        // the Min frames. The gap to MaxRunSeconds absorbs the slowest loads.
        private const double TargetSeconds = 50d;
        private const int WarmupFrames = 10;
        private const int MinWarmupFrames = 3;
        private const double WarmupShare = 0.25d;
        private const int SampleFrames = 30;
        private const int MinSampleFrames = 10;
        private const float LoopAtProgress = 0.75f;
        private const float StopAtBudgets = 2f;

        // A sweep's next count is cut to what its last two points extrapolate to this many budgets above its
        // first point.
        private const double PointCapBudgets = 3d;

        // A heavy pool can pass the budget at the first point; a fit and its R2 need at least three.
        private const int MinSweepPoints = 3;
        private const int AreaFactorUnits = 8;

        // Where each sweep starts and the most units it may reach; BenchmarkMath.SweepCounts spreads it.
        private static readonly (DemandDimension Dimension, int Start, int Max)[] Sweeps =
        {
            (DemandDimension.Instances, 500, 64_000),
            (DemandDimension.Keyframes, 2_000, 256_000),
            (DemandDimension.ParentLinks, 500, 28_000),
            (DemandDimension.Colliders, 200, 16_000),
            (DemandDimension.Texts, 16, 512),
            (DemandDimension.Glyphs, 500, 64_000),
            (DemandDimension.Effects, 2, 64),
            (DemandDimension.TransparentShapes, 200, 8_000),
            (DemandDimension.OpaqueBatches, 16, 512),
            (DemandDimension.TransparentArea, 1, 32),
            (DemandDimension.OpaqueArea, 1, 32),
            (DemandDimension.PostPasses, 1, 12),
        };

        // Spec check 7. Each part is sized by its fitted slope to cost MixShare of the budget, so none is
        // noise.
        private const double MixShare = 0.5;

        private static readonly DemandDimension[][] Mixes =
        {
            new[] { DemandDimension.TransparentArea, DemandDimension.Effects },
            new[] { DemandDimension.TransparentArea, DemandDimension.PostPasses },
            new[] { DemandDimension.TransparentArea, DemandDimension.Effects, DemandDimension.PostPasses },
        };

        private static readonly (AntiAliasingType Type, MsaaType Msaa)[] AreaModes =
        {
            (AntiAliasingType.Msaa, MsaaType.X2),
            (AntiAliasingType.Msaa, MsaaType.X4),
            (AntiAliasingType.Msaa, MsaaType.X8),
            (AntiAliasingType.Fxaa, MsaaType.X2),
        };

        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly BusyGateService _busy;
        private readonly DeviceProfileService _profiles;
        private readonly LevelDemandAnalyzer _analyzer;

        private readonly Subject<bool> _running = new();
        private readonly BenchmarkStatus _status = new();
        private readonly Stopwatch _watch = new();
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly List<double> _cpu = new(SampleFrames);
        private readonly List<double> _gpu = new(SampleFrames);
        private readonly StressPart[] _part = new StressPart[1];

        // Every FrameTiming field the CPU side could be read from, logged raw per point: a new platform's
        // reading is checked against FrameTimingWork by these (history, section 0a).
        private readonly List<double>[] _raw =
        {
            new(SampleFrames), new(SampleFrames), new(SampleFrames), new(SampleFrames), new(SampleFrames),
        };

        private bool _gpuTiming;
        private bool _overflowed;
        private bool _sweepOverflowed;
        private bool _loaded;
        private LevelMeta _ownMeta;
        private CancellationTokenSource _run;

        public DeviceBenchmarkService(GameData gameData, PlayerService playerService, LevelPlayer player,
            LevelPlayerSettings playerSettings, BusyGateService busy, DeviceProfileService profiles,
            LevelDemandAnalyzer analyzer)
        {
            _gameData = gameData;
            _playerService = playerService;
            _player = player;
            _playerSettings = playerSettings;
            _busy = busy;
            _profiles = profiles;
            _analyzer = analyzer;
        }

        /// <summary> True for the whole run. A screen that plays a level of its own (the menu background)
        /// yields it while this holds. </summary>
        public bool IsRunning { get; private set; }

        /// <summary> Fires true when a run starts and false when it ends, however it ends. </summary>
        public IObservable<bool> RunningChanged => _running;

        /// <summary> The run in progress, or the last one; polled by the overlay. </summary>
        public BenchmarkStatus Status => _status;

        /// <summary> Stops the run in progress; it ends <see cref="BenchmarkResult.Cancelled"/>. </summary>
        public void Cancel() => _run?.Cancel();

        /// <summary> Runs the whole stress test and writes the profile it produced. </summary>
        public async UniTask<BenchmarkResult> RunAsync(CancellationToken token = default)
        {
            if (IsRunning) return BenchmarkResult.Busy;
            if (!_busy.TryEnter(out var slot)) return BenchmarkResult.Busy;

            using var _ = slot;
            using var run = CancellationTokenSource.CreateLinkedTokenSource(token);
            _run = run;
            token = run.Token;
            IsRunning = true;
            _status.Reset(Sweeps.Length, MaxRunSeconds);
            _watch.Restart();
            _running.OnNext(true);

            var graphics = _gameData.Settings.Graphics.Copy();
            var vSync = QualitySettings.vSyncCount;
            var targetFrameRate = Application.targetFrameRate;

            try
            {
                // Two frames: the background notices on its next tick and disposes its level in it.
                await UniTask.NextFrame(token);
                await UniTask.NextFrame(token);
                if (_playerService.IsInitialized) return BenchmarkResult.LevelOpen;

                var profile = await Measure(graphics, token);
                LogProfile(profile);
                _status.Stage = BenchmarkStage.Saving;
                await _profiles.Save(profile, token);
                BHLogger.Log<DeviceBenchmarkService>($"[benchmark] done in {_watch.Elapsed.TotalSeconds:0.0} s");
                return BenchmarkResult.Done;
            }
            catch (TimeoutException)
            {
                BHLogger.LogWarning<DeviceBenchmarkService>(
                    $"[benchmark] stopped at the {MaxRunSeconds:0} s limit after {_status.Step} of " +
                    $"{_status.Steps} stress levels; nothing written");
                return BenchmarkResult.TimedOut;
            }
            catch (OperationCanceledException)
            {
                BHLogger.Log<DeviceBenchmarkService>($"[benchmark] cancelled after {_status.Step} stress levels");
                return BenchmarkResult.Cancelled;
            }
            catch (Exception exception)
            {
                BHLogger.LogException<DeviceBenchmarkService>(exception);
                return BenchmarkResult.Failed;
            }
            finally
            {
                if (_loaded) Unload();
                _gameData.Settings.Graphics.Pull(graphics);
                _gameData.SettingsChanged();
                QualitySettings.vSyncCount = vSync;
                Application.targetFrameRate = targetFrameRate;
                _watch.Stop();
                _status.ElapsedSeconds = _watch.Elapsed.TotalSeconds;
                _run = null;
                IsRunning = false;
                _running.OnNext(false);
            }
        }

        public void Dispose()
        {
            _run?.Cancel();
            _running.Dispose();
        }

        private async UniTask<DeviceProfile> Measure(GraphicsSettings original, CancellationToken token)
        {
            var targetFps = Math.Max(1, DeviceProfileService.ScoreSettingsOf(_gameData.Settings).TargetFps);
            var budget = 1000d / targetFps;
            ApplyNeutral(AntiAliasingType.None, MsaaType.X2);
            _status.TargetFps = targetFps;
            _status.BudgetMs = budget;
            _status.Steps = PlannedSteps();

            _status.Stage = BenchmarkStage.EmptyLevel;
            _gpuTiming = true;
            var empty = await MeasurePoint(DemandDimension.Instances, 0, StressBaseline.Of(0), token);
            _gpuTiming = empty.Gpu > 0d;
            _status.GpuTiming = _gpuTiming;
            _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Base, BenchmarkVerdict.Pass, empty.Cpu,
                empty.Gpu));

            var profile = new DeviceProfile
            {
                DeviceModel = SystemInfo.deviceModel,
                GpuName = SystemInfo.graphicsDeviceName,
                ScreenWidth = Screen.width,
                ScreenHeight = Screen.height,
                GpuTiming = _gpuTiming,
                CpuBase = (float)empty.Cpu,
                GpuBase = (float)empty.Gpu,
                MeasuredAt = DateTime.UtcNow,
            };

            var trusted = true;
            var slopes = new double[DemandDimensions.Count];
            var areaUp = default(LinearFit);
            var areaUnits = new List<int>();
            for (var i = 0; i < Sweeps.Length; i++)
            {
                var (dimension, start, max) = Sweeps[i];
                max = FittingMax(dimension, start, max, true);
                _status.Stage = BenchmarkStage.Sweep;
                _status.Sweep = i + 1;
                _status.Dimension = dimension;
                var points = await SweepFitting(dimension, start, max, budget, token);
                var (cpu, gpu) = FitBoth(dimension, points, "up");

                profile.CpuCoefficients[(int)dimension] = (float)Math.Max(0d, cpu.Slope);
                profile.GpuCoefficients[(int)dimension] = (float)Math.Max(0d, gpu.Slope);
                profile.CpuFit[(int)dimension] = (float)cpu.R2;
                profile.GpuFit[(int)dimension] = (float)gpu.R2;
                var dominant = Dominant(cpu, gpu, points);
                trusted &= dominant.PassesLinearity;
                slopes[(int)dimension] = dominant.Slope;
                AddResult(dimension, dominant, points.Count);
                if (dimension != DemandDimension.TransparentArea) continue;

                areaUp = dominant;
                areaUnits = points.Select(p => p.Units).ToList();
            }

            // The thermal check: the area sweep's own counts again, downwards, after everything else ran hot.
            _status.Stage = BenchmarkStage.ThermalCheck;
            areaUnits.Reverse();
            var areaMax = Array.Find(Sweeps, s => s.Dimension == DemandDimension.TransparentArea).Max;
            var downPoints = await Sweep(DemandDimension.TransparentArea, areaUnits, budget, true, token, areaMax);
            var (downCpu, downGpu) = FitBoth(DemandDimension.TransparentArea, downPoints, "down");
            var areaDown = Dominant(downCpu, downGpu, downPoints);
            profile.DriftError = (float)BenchmarkMath.Drift(areaUp.Slope, areaDown.Slope);
            var steady = BenchmarkMath.PassesDrift(areaUp, areaDown);
            trusted &= steady;
            _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Drift,
                steady ? BenchmarkVerdict.Pass : BenchmarkVerdict.Fail, profile.DriftError));

            _status.Stage = BenchmarkStage.Mixes;
            await MeasureMixes(profile, slopes, targetFps, token);
            _status.Stage = BenchmarkStage.AntiAliasing;
            await MeasureAreaFactors(profile, original, token);
            _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.AreaFactors, BenchmarkVerdict.Pass,
                factors: (float[])profile.AreaFactors.Clone()));

            profile.Trusted = trusted;
            _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Profile,
                trusted ? BenchmarkVerdict.Pass : BenchmarkVerdict.Fail));
            return profile;
        }

        // Every stress level the run plays when no sweep stops early: what the overlay counts towards and
        // what the pacing shares the time over.
        private int PlannedSteps()
        {
            var steps = 1;
            foreach (var (dimension, start, max) in Sweeps)
            {
                var counts = BenchmarkMath.SweepCounts(start, FittingMax(dimension, start, max, false));
                PoolFor(dimension, counts);
                steps += dimension == DemandDimension.TransparentArea ? 2 * counts.Count : counts.Count;
            }

            return steps + Mixes.Length + 2 * (1 + AreaModes.Length);
        }

        private void AddResult(DemandDimension dimension, LinearFit fit, int points)
        {
            var verdict = fit.IsFlat ? BenchmarkVerdict.Flat
                : fit.PassesLinearity ? BenchmarkVerdict.Pass : BenchmarkVerdict.Fail;
            _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Sweep, verdict, fit.R2, fit.Rise,
                dimension, points));
        }

        // Logged only: a failing mix stops the calibration plan, it does not untrust one device.
        private async UniTask MeasureMixes(DeviceProfile profile, double[] slopes, int targetFps,
            CancellationToken token)
        {
            var settings = new ScoreSettings
            {
                TargetFps = targetFps,
                RenderScale = 1f,
                AntiAliasing = AntiAliasingType.None,
                Msaa = MsaaType.X2,
                Effects = true,
                EffectsFps = 0,
                PostProcessing = true,
            };

            for (var i = 0; i < Mixes.Length; i++)
            {
                var parts = Mixes[i].Select(d => new StressPart(d, MixUnits(d, slopes[(int)d], 1000d / targetFps)))
                    .ToList();
                var name = string.Join(" + ", parts);
                var window = await MeasureLevel(StressLevelGenerator.CreateMix(parts), parts, token);
                if (window == null || _overflowed)
                {
                    BHLogger.LogWarning<DeviceBenchmarkService>($"[benchmark] mix {name}: not measured");
                    _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Mix, BenchmarkVerdict.NotMeasured,
                        index: i + 1));
                    continue;
                }

                var (predictedCpu, predictedGpu) = PerformanceScore.WindowSides(new DemandWindow(0f, window), profile,
                    settings);
                var measuredCpu = BenchmarkMath.Median(_cpu);
                var measuredGpu = BenchmarkMath.Median(_gpu);
                var predicted = Math.Max(predictedCpu, predictedGpu);
                var measured = Math.Max(measuredCpu, measuredGpu);
                var error = PerformanceValidation.RelativeError(predicted, measured);
                var additive = PerformanceValidation.PassesAdditivity(predicted, measured);

                BHLogger.Log<DeviceBenchmarkService>(
                    $"[benchmark] mix {name}: predicted cpu {predictedCpu:0.###} gpu {predictedGpu:0.###} " +
                    $"-> {predicted:0.###} ms, measured cpu {measuredCpu:0.###} gpu {measuredGpu:0.###} " +
                    $"-> {measured:0.###} ms, error {error:0.###} ({(additive ? "pass" : "FAIL")}), " +
                    $"jensen {PerformanceValidation.JensenGap(_cpu, _gpu):0.###} ms");
                _status.Results.Add(new BenchmarkResultLine(BenchmarkResultKind.Mix,
                    additive ? BenchmarkVerdict.Pass : BenchmarkVerdict.Fail, error, index: i + 1));
            }
        }

        // An area unit is UnitArea of x; a free dimension (no slope) takes its sweep's largest count.
        private static int MixUnits(DemandDimension dimension, double slope, double budget)
        {
            var sweep = Array.Find(Sweeps, s => s.Dimension == dimension);
            var max = Math.Min(sweep.Max,
                StressLevelGenerator.MaxUnits(dimension, StressLevelGenerator.PoolFor(dimension, sweep.Max)));
            if (!(slope > 0d)) return max;

            var perUnit = DemandDimensions.IsArea(dimension) ? StressLevelGenerator.UnitArea : 1d;
            var units = MixShare * budget / slope / perUnit;
            return (int)Math.Max(1d, Math.Min(max, Math.Round(units)));
        }

        private async UniTask MeasureAreaFactors(DeviceProfile profile, GraphicsSettings original,
            CancellationToken token)
        {
            var none = await AreaSlope(token);
            foreach (var (type, msaa) in AreaModes)
            {
                ApplyNeutral(type, msaa);
                var slope = await AreaSlope(token);
                profile.AreaFactors[PerformanceRules.AreaFactorIndex(type, msaa)] =
                    none > 0d ? (float)Math.Max(0d, slope / none) : 1f;
            }

            ApplyNeutral(original.AntiAliasing.Type, original.AntiAliasing.MSAA);
        }

        private async UniTask<double> AreaSlope(CancellationToken token)
        {
            var baseline = StressBaseline.Of(AreaFactorUnits);
            var low = await MeasurePoint(DemandDimension.TransparentArea, 0, baseline, token);
            var high = await MeasurePoint(DemandDimension.TransparentArea, AreaFactorUnits, baseline, token);
            var dx = high.X - low.X;
            if (dx <= 0d) return 0d;

            return _gpuTiming ? (high.Gpu - low.Gpu) / dx : (high.Cpu - low.Cpu) / dx;
        }

        // Halved until the largest stress level of the sweep fits this device's frame, so none overflows.
        private int FittingMax(DemandDimension dimension, int start, int max, bool log)
        {
            var fitted = max;
            while (fitted / 2 >= start && !FitsFrame(SweepObjects(dimension, fitted))) fitted /= 2;
            if (log && fitted < max)
                BHLogger.Log<DeviceBenchmarkService>(
                    $"[benchmark] {dimension}: this device's frame holds {_playerSettings.Maximum.Instances} " +
                    $"objects, sweep capped at {fitted}");
            return fitted;
        }

        // Lockstep: StressLevelGenerator.Build - the spine, the pool, and the extras of Instances.
        private static int SweepObjects(DemandDimension dimension, int units)
            => StressLevelGenerator.SpineLength + StressLevelGenerator.PoolFor(dimension, units).Pool
                                                + (dimension == DemandDimension.Instances ? units : 0);

        // Every stress object plays the whole level, so its object count is the frame's instance demand;
        // one slot more for the frame's reserved camera index.
        private bool FitsFrame(int objects) => objects + 1 <= _playerSettings.Maximum.Instances;

        // The fallback for a channel other than instances overflowing at the first point: the range is
        // halved until the sweep fits or has its points.
        private async UniTask<List<Point>> SweepFitting(DemandDimension dimension, int start, int max, double budget,
            CancellationToken token)
        {
            while (true)
            {
                var points = await Sweep(dimension, BenchmarkMath.SweepCounts(start, max), budget, false, token);
                if (points.Count >= MinSweepPoints || !_sweepOverflowed || max / 2 < start) return points;

                BHLogger.LogWarning<DeviceBenchmarkService>(
                    $"[benchmark] {dimension}: {points.Count} points before this device's frame overflowed, " +
                    $"retried up to {max / 2}");
                max /= 2;
            }
        }

        private async UniTask<List<Point>> Sweep(DemandDimension dimension, List<int> counts, double budget,
            bool whole, CancellationToken token, int sizeFor = 0)
        {
            var points = new List<Point>(counts.Count);
            _sweepOverflowed = false;
            if (counts.Count == 0) return points;

            var baseline = PoolFor(dimension, counts, sizeFor);
            if (counts.Count == 0) return points;
            foreach (var planned in counts)
            {
                var units = planned;
                if (!whole && points.Count >= 2)
                {
                    units = Capped(planned, points, Cost(points[0]) + PointCapBudgets * budget);
                    if (units <= points[points.Count - 1].Units)
                    {
                        // Too heavy to go further: a point inside the range still gives the fit its third.
                        if (points.Count >= MinSweepPoints) break;
                        units = (int)Math.Round(Math.Sqrt((double)points[0].Units * points[1].Units));
                        if (units <= points[0].Units || units >= points[1].Units) break;
                    }
                }

                var point = await MeasurePoint(dimension, units, baseline, token);
                if (point.Overflowed)
                {
                    _sweepOverflowed = true;
                    break;
                }

                points.Add(point);
                if (!whole && points.Count >= MinSweepPoints && Cost(point) > Cost(points[0]) + StopAtBudgets * budget)
                    break;
            }

            return points;
        }

        // The count the last two points extrapolate to limitMs; the planned one when they do not rise.
        private static int Capped(int planned, List<Point> points, double limitMs)
        {
            if (points.Count < 2) return planned;

            var a = points[points.Count - 2];
            var b = points[points.Count - 1];
            var perUnit = (Cost(b) - Cost(a)) / (b.Units - a.Units);
            if (!(perUnit > 0d)) return planned;

            var units = b.Units + (limitMs - Cost(b)) / perUnit;
            return (int)Math.Max(0d, Math.Min(planned, Math.Floor(units)));
        }

        private static double Cost(Point point) => Math.Max(point.Cpu, point.Gpu);

        private async UniTask<Point> MeasurePoint(DemandDimension dimension, int units, StressBaseline baseline,
            CancellationToken token)
        {
            _part[0] = new StressPart(dimension, units);
            var window = await MeasureLevel(StressLevelGenerator.Create(dimension, units, baseline), _part, token);
            var x = window != null ? window[(int)dimension] : units;
            return new Point(units, x, BenchmarkMath.Median(_cpu), BenchmarkMath.Median(_gpu), _overflowed);
        }

        /// <summary> Plays <paramref name="level"/>, leaving its sampled frames in <c>_cpu</c> and
        /// <c>_gpu</c>; returns the analyzer's reading of its full window, or null when it has none.
        /// </summary>
        private async UniTask<float[]> MeasureLevel(Level level, IReadOnlyList<StressPart> parts,
            CancellationToken token)
        {
            _status.Step++;
            _status.Point.Clear();
            _status.Point.AddRange(parts);
            SetPhase(BenchmarkPhase.Loading, 0);
            _cpu.Clear();
            _gpu.Clear();
            foreach (var raw in _raw) raw.Clear();
            _overflowed = false;
            if (!FitsFrame(level.Game.Objects.Count))
            {
                BHLogger.LogWarning<DeviceBenchmarkService>(
                    $"[benchmark] {string.Join(" + ", parts)}: {level.Game.Objects.Count} objects, this device's " +
                    $"frame holds {_playerSettings.Maximum.Instances}; not played");
                _overflowed = true;
                return null;
            }

            var loading = Stopwatch.StartNew();

            Load(level);
            await _playerService.InitLevel(token);
            var windows = _analyzer.AnalyzeWindows(level, ref _gameData.LevelState, _gameData.PlayerTime);
            _status.LoadMs = loading.Elapsed.TotalMilliseconds;

            // The time left, shared over the stress levels left; this one already counts as begun.
            var slice = Math.Max(0d, TargetSeconds - _watch.Elapsed.TotalSeconds)
                        / Math.Max(1, _status.Steps - _status.Step + 1);
            var begun = _watch.Elapsed.TotalSeconds;

            // An overflowing level is known after its first frame and is not worth sampling.
            SetPhase(BenchmarkPhase.WarmingUp, WarmupFrames);
            while (!_overflowed && _status.Frame < WarmupFrames
                   && (_status.Frame < MinWarmupFrames || _watch.Elapsed.TotalSeconds - begun < slice * WarmupShare))
            {
                await PlayFrame(token);
                _overflowed |= _player.LevelFrameState.FrameIds.HasOverflow;
            }

            SetPhase(BenchmarkPhase.Sampling, SampleFrames);
            while (!_overflowed && _status.Frame < SampleFrames
                   && (_status.Frame < MinSampleFrames || _watch.Elapsed.TotalSeconds - begun < slice))
            {
                await PlayFrame(token);
                _overflowed |= _player.LevelFrameState.FrameIds.HasOverflow;
                Sample();
            }

            Unload();
            LogRaw(parts);
            _status.LastPoint.Clear();
            _status.LastPoint.AddRange(parts);
            _status.LastCpuMs = BenchmarkMath.Median(_cpu);
            _status.LastGpuMs = BenchmarkMath.Median(_gpu);
            return windows.Count > 1 ? windows[1] : null;
        }

        private async UniTask PlayFrame(CancellationToken token)
        {
            if (_playerService.GetLevelProgress() >= LoopAtProgress) _playerService.SeekFrame(FrameRules.MinFrame);

            FrameTimingManager.CaptureFrameTimings();
            await UniTask.NextFrame(token);
            _status.Frame++;
            _status.ElapsedSeconds = _watch.Elapsed.TotalSeconds;
            if (_status.ElapsedSeconds > MaxRunSeconds) throw new TimeoutException();
        }

        private void SetPhase(BenchmarkPhase phase, int frames)
        {
            _status.Phase = phase;
            _status.Frame = 0;
            _status.Frames = frames;
        }

        // GPU time when the device reports it; the frame interval with vsync off otherwise, all on the CPU
        // side.
        private void Sample()
        {
            if (_gpuTiming && FrameTimingManager.GetLatestTimings(1, _timing) == 1 && _timing[0].gpuFrameTime > 0d)
            {
                _raw[0].Add(_timing[0].cpuMainThreadFrameTime);
                _raw[1].Add(_timing[0].cpuMainThreadPresentWaitTime);
                _raw[2].Add(_timing[0].cpuRenderThreadFrameTime);
                _raw[3].Add(_timing[0].cpuFrameTime);
                _raw[4].Add(Time.unscaledDeltaTime * 1000d);
                _cpu.Add(FrameTimingWork.CpuMs(_timing[0]));
                _gpu.Add(_timing[0].gpuFrameTime);
                return;
            }

            _cpu.Add(Time.unscaledDeltaTime * 1000d);
            _gpu.Add(0d);
        }

        private void LogRaw(IReadOnlyList<StressPart> parts)
        {
            if (_raw[0].Count == 0) return;
            BHLogger.Log<DeviceBenchmarkService>(
                $"[benchmark] raw {string.Join(" + ", parts)}: main {BenchmarkMath.Median(_raw[0]):0.###} " +
                $"present wait {BenchmarkMath.Median(_raw[1]):0.###} render {BenchmarkMath.Median(_raw[2]):0.###} " +
                $"cpu frame {BenchmarkMath.Median(_raw[3]):0.###} gpu {BenchmarkMath.Median(_gpu):0.###} " +
                $"interval {BenchmarkMath.Median(_raw[4]):0.###}, {_raw[0].Count} frames");
        }

        private void Load(Level level)
        {
            _gameData.SetLevel(level);
            _loaded = true;
            if (!_gameData.MetaInfo.IsValid())
            {
                _ownMeta = new LevelMeta();
                _gameData.SetMeta(new LevelMetaInfo(new DirectoryInfo(Application.temporaryCachePath), _ownMeta));
            }

            // Nobody launched it: no bot, no checkpoints, no deaths, and no hit ever lands.
            _gameData.SetPlayerInfo(new LevelPlayerInfo(false, BotKind.None, 0, 1f, LevelRules.NullSeed,
                LaunchSource.MenuBackground, noCollision: true));
        }

        private void Unload()
        {
            _loaded = false;
            _playerService.DisposeLevel();
            _gameData.ClearLevel();

            if (ReferenceEquals(_gameData.MetaInfo.Meta, _ownMeta)) _gameData.ClearMeta();
            _ownMeta = null;
        }

        // The neutral ground every coefficient is measured on: native scale, every pass on, effects every
        // frame, the fastest frame rate the display allows. Only the anti-aliasing mode moves, for the
        // area factors.
        private void ApplyNeutral(AntiAliasingType type, MsaaType msaa)
        {
            var graphics = _gameData.Settings.Graphics;
            graphics.Display.RenderScale = 1f;
            graphics.AntiAliasing.Type = type;
            graphics.AntiAliasing.MSAA = msaa;
            graphics.Effects.Render = true;
            graphics.Effects.FpsTarget = FramerateTarget.Default;
            graphics.PostProcessing.Render = true;
            graphics.FpsTarget = FramerateTarget.ScreenHz;
            _gameData.SettingsChanged();

            // -1 is no cap on a desktop and the platform's own 30 on a phone
            // (FramerateReadout.MobileDefault).
            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = Application.isMobilePlatform ? graphics.GetFramerate() : -1;
        }

        // A count no pool can hold is dropped rather than generated. sizeFor keeps a repeated sweep on its
        // first pass's pool.
        private static StressBaseline PoolFor(DemandDimension dimension, List<int> counts, int sizeFor = 0)
        {
            var baseline = StressLevelGenerator.PoolFor(dimension, Math.Max(sizeFor, counts.Max()));
            var max = StressLevelGenerator.MaxUnits(dimension, baseline);
            counts.RemoveAll(units => units > max);
            return baseline;
        }

        private (LinearFit Cpu, LinearFit Gpu) FitBoth(DemandDimension dimension, List<Point> points, string pass)
        {
            var x = new List<double>(points.Count);
            var cpu = new List<double>(points.Count);
            var gpu = new List<double>(points.Count);
            var log = new StringBuilder($"[benchmark] {dimension} {pass}:");
            foreach (var point in points)
            {
                x.Add(point.X);
                cpu.Add(point.Cpu);
                gpu.Add(point.Gpu);
                log.Append($" ({point.X:0.###}, cpu {point.Cpu:0.###}, gpu {point.Gpu:0.###})");
            }

            var cpuFit = BenchmarkMath.Fit(x, cpu);
            var gpuFit = BenchmarkMath.Fit(x, gpu);
            log.Append($" | cpu slope {cpuFit.Slope:0.######} R2 {cpuFit.R2:0.####} rise {cpuFit.Rise:0.###}");
            log.Append($" | gpu slope {gpuFit.Slope:0.######} R2 {gpuFit.R2:0.####} rise {gpuFit.Rise:0.###}");
            BHLogger.Log<DeviceBenchmarkService>(log.ToString());
            return (cpuFit, gpuFit);
        }

        // The side whose time rose more across the sweep is the one the gate reads; the other side's slope
        // is near zero and its R² is noise.
        private static LinearFit Dominant(LinearFit cpu, LinearFit gpu, List<Point> points)
        {
            if (points.Count < 2) return cpu;
            var first = points[0];
            var last = points[points.Count - 1];
            return Math.Abs(last.Gpu - first.Gpu) > Math.Abs(last.Cpu - first.Cpu) ? gpu : cpu;
        }

        private static void LogProfile(DeviceProfile profile)
        {
            BHLogger.Log<DeviceBenchmarkService>(
                $"[benchmark] {profile.DeviceModel} / {profile.GpuName} {profile.ScreenWidth}x{profile.ScreenHeight}: " +
                $"cpu base {profile.CpuBase:0.###}, gpu base {profile.GpuBase:0.###}, gpu timing {profile.GpuTiming}, " +
                $"drift {profile.DriftError:0.###}, area factors [{string.Join(", ", profile.AreaFactors)}], " +
                $"trusted {profile.Trusted}");
        }

        private readonly struct Point
        {
            public readonly int Units;
            public readonly double X;
            public readonly double Cpu;
            public readonly double Gpu;
            public readonly bool Overflowed;

            public Point(int units, double x, double cpu, double gpu, bool overflowed)
            {
                Units = units;
                X = x;
                Cpu = cpu;
                Gpu = gpu;
                Overflowed = overflowed;
            }
        }
    }
}