using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using BH.Core.Models;
using BH.GamePlayer;
using BH.GamePlayer.Models;
using BH.SDK.Generators.Performance;
using BH.SDK.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Enums.Meta;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Models.SettingGroups;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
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
    }

    // The procedure is the spec's (Docs/Plans/LEVEL_PERFORMANCE_RATING_SPEC.md, "The stress test"); why it is
    // shaped this way: Docs/Architecture/PERFORMANCE_RATING.md. Every sweep's raw points go to the log.

    /// <summary> Measures this device: plays every stress level through the real player, fits milliseconds
    /// per unit of each demand dimension, and writes the profile. Main thread; one run at a time. </summary>
    public sealed class DeviceBenchmarkService : IDisposable
    {
        private const int WarmupFrames = 30;
        private const int SampleFrames = 60;
        private const float LoopAtProgress = 0.75f;
        private const float StopAtBudgets = 2f;
        private const int AreaFactorUnits = 8;

        // Where each sweep starts and the most units it may reach; it doubles from the start.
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
        private readonly BusyGateService _busy;
        private readonly DeviceProfileService _profiles;
        private readonly LevelDemandAnalyzer _analyzer;

        private readonly Subject<string> _progress = new();
        private readonly FrameTiming[] _timing = new FrameTiming[1];
        private readonly List<double> _cpu = new(SampleFrames);
        private readonly List<double> _gpu = new(SampleFrames);

        private bool _gpuTiming;
        private bool _loaded;
        private LevelMeta _ownMeta;

        public DeviceBenchmarkService(GameData gameData, PlayerService playerService, LevelPlayer player,
            BusyGateService busy, DeviceProfileService profiles, LevelDemandAnalyzer analyzer)
        {
            _gameData = gameData;
            _playerService = playerService;
            _player = player;
            _busy = busy;
            _profiles = profiles;
            _analyzer = analyzer;
        }

        /// <summary> True for the whole run. A screen that plays a level of its own (the menu background)
        /// yields it while this holds. </summary>
        public bool IsRunning { get; private set; }

        /// <summary> One line per measured point, for a progress readout. </summary>
        public IObservable<string> Progress => _progress;

        /// <summary> Runs the whole stress test and writes the profile it produced. </summary>
        public async UniTask<BenchmarkResult> RunAsync(CancellationToken token = default)
        {
            if (IsRunning) return BenchmarkResult.Busy;
            if (!_busy.TryEnter(out var slot)) return BenchmarkResult.Busy;

            using var _ = slot;
            IsRunning = true;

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
                await _profiles.Save(profile, token);
                return BenchmarkResult.Done;
            }
            catch (OperationCanceledException)
            {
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
                IsRunning = false;
            }
        }

        public void Dispose() => _progress.Dispose();

        private async UniTask<DeviceProfile> Measure(GraphicsSettings original, CancellationToken token)
        {
            var budget = 1000d / Math.Max(1, DeviceProfileService.ScoreSettingsOf(_gameData.Settings).TargetFps);
            ApplyNeutral(AntiAliasingType.None, MsaaType.X2);

            _gpuTiming = true;
            var empty = await MeasurePoint(DemandDimension.Instances, 0, StressBaseline.Of(0), token);
            _gpuTiming = empty.Gpu > 0d;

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
            var areaUp = 0d;
            foreach (var (dimension, start, max) in Sweeps)
            {
                var points = await Sweep(dimension, BenchmarkMath.SweepCounts(start, max), budget, false, token);
                var (cpu, gpu) = FitBoth(dimension, points, "up");

                profile.CpuCoefficients[(int)dimension] = (float)Math.Max(0d, cpu.Slope);
                profile.GpuCoefficients[(int)dimension] = (float)Math.Max(0d, gpu.Slope);
                profile.CpuFit[(int)dimension] = (float)cpu.R2;
                profile.GpuFit[(int)dimension] = (float)gpu.R2;
                trusted &= Dominant(cpu, gpu, points).IsLinear;

                if (dimension == DemandDimension.TransparentArea) areaUp = Dominant(cpu, gpu, points).Slope;
            }

            // The thermal check: the same area sweep again, downwards, after everything else ran hot.
            var area = Array.Find(Sweeps, s => s.Dimension == DemandDimension.TransparentArea);
            var down = BenchmarkMath.SweepCounts(area.Start, area.Max);
            down.Reverse();
            var downPoints = await Sweep(DemandDimension.TransparentArea, down, budget, true, token);
            var (downCpu, downGpu) = FitBoth(DemandDimension.TransparentArea, downPoints, "down");
            profile.DriftError = (float)BenchmarkMath.Drift(areaUp, Dominant(downCpu, downGpu, downPoints).Slope);
            trusted &= profile.DriftError <= PerformanceRules.MaxDriftError;

            await MeasureAreaFactors(profile, original, token);

            profile.Trusted = trusted;
            return profile;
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

        private async UniTask<List<Point>> Sweep(DemandDimension dimension, List<int> counts, double budget,
            bool whole, CancellationToken token)
        {
            var points = new List<Point>(counts.Count);
            if (counts.Count == 0) return points;

            var baseline = PoolFor(dimension, counts);
            if (counts.Count == 0) return points;
            foreach (var units in counts)
            {
                var point = await MeasurePoint(dimension, units, baseline, token);
                if (point.Overflowed) break;

                points.Add(point);
                _progress.OnNext($"{dimension} n={units}");
                if (!whole && Math.Max(point.Cpu, point.Gpu) > StopAtBudgets * budget) break;
            }

            return points;
        }

        private async UniTask<Point> MeasurePoint(DemandDimension dimension, int units, StressBaseline baseline,
            CancellationToken token)
        {
            var level = StressLevelGenerator.Create(dimension, units, baseline);
            Load(level);
            await _playerService.InitLevel(token);

            var windows = _analyzer.AnalyzeWindows(level, ref _gameData.LevelState, _gameData.PlayerTime);
            var x = windows.Count > 1 ? windows[1][(int)dimension] : units;

            _cpu.Clear();
            _gpu.Clear();
            var overflowed = false;
            for (var frame = 0; frame < WarmupFrames + SampleFrames; frame++)
            {
                if (_playerService.GetLevelProgress() >= LoopAtProgress) _playerService.SeekFrame(FrameRules.MinFrame);

                FrameTimingManager.CaptureFrameTimings();
                await UniTask.NextFrame(token);
                if (frame < WarmupFrames) continue;

                overflowed |= _player.LevelFrameState.FrameIds.HasOverflow;
                Sample();
            }

            Unload();
            return new Point(x, BenchmarkMath.Median(_cpu), BenchmarkMath.Median(_gpu), overflowed);
        }

        // GPU time when the device reports it; the frame interval with vsync off otherwise, all on the CPU side.
        private void Sample()
        {
            if (_gpuTiming && FrameTimingManager.GetLatestTimings(1, _timing) == 1 && _timing[0].gpuFrameTime > 0d)
            {
                var wait = Math.Max(0d, _timing[0].cpuMainThreadPresentWaitTime);
                _cpu.Add(Math.Max(0d, _timing[0].cpuMainThreadFrameTime - wait));
                _gpu.Add(_timing[0].gpuFrameTime);
                return;
            }

            _cpu.Add(Time.unscaledDeltaTime * 1000d);
            _gpu.Add(0d);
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
        // frame, no frame cap. Only the anti-aliasing mode moves, for the area factors.
        private void ApplyNeutral(AntiAliasingType type, MsaaType msaa)
        {
            var graphics = _gameData.Settings.Graphics;
            graphics.Display.RenderScale = 1f;
            graphics.AntiAliasing.Type = type;
            graphics.AntiAliasing.MSAA = msaa;
            graphics.Effects.Render = true;
            graphics.Effects.FpsTarget = FramerateTarget.Default;
            graphics.PostProcessing.Render = true;
            _gameData.SettingsChanged();

            QualitySettings.vSyncCount = 0;
            Application.targetFrameRate = -1;
        }

        // A count no pool can hold is dropped rather than generated.
        private static StressBaseline PoolFor(DemandDimension dimension, List<int> counts)
        {
            var baseline = StressLevelGenerator.PoolFor(dimension, counts.Max());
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
            log.Append($" | cpu slope {cpuFit.Slope:0.######} R2 {cpuFit.R2:0.####}");
            log.Append($" | gpu slope {gpuFit.Slope:0.######} R2 {gpuFit.R2:0.####}");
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
            public readonly double X;
            public readonly double Cpu;
            public readonly double Gpu;
            public readonly bool Overflowed;

            public Point(double x, double cpu, double gpu, bool overflowed)
            {
                X = x;
                Cpu = cpu;
                Gpu = gpu;
                Overflowed = overflowed;
            }
        }
    }
}
