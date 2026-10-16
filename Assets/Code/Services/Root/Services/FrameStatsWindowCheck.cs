using System;
using System.Collections.Generic;
using System.Text;
using BH.GamePlayer.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Meta;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Performance;
using BH.Shared.Logging;
using UniRx;
using UnityEngine;

namespace BH.Services.Root.Services
{
    // Spec check 9 on the device itself; what the line means and how to run it:
    // Docs/Architecture/PERFORMANCE_RATING.md, "Checking a device".

    /// <summary> With <c>--frame-stats-windows</c>: predicts every demand window of the level being played,
    /// collects the measured frame times into the same windows, and logs the comparison when the level is
    /// disposed. </summary>
    public sealed class FrameStatsWindowCheck : IDisposable
    {
        // A window touched by a few frames only (a seek, the last frames before quitting) is not a
        // measurement.
        private const int MinWindowFrames = 8;
        private const int HottestShown = 3;

        private readonly string _screen;
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly LevelDemandAnalyzer _analyzer;
        private readonly DeviceProfileService _profiles;
        private readonly CompositeDisposable _disposables = new();

        private List<float[]> _windows;
        private List<double>[] _cpu;
        private List<double>[] _gpu;
        private DeviceProfile _profile;
        private string _profileName;
        private ScoreSettings _settings;
        private string _level;
        private int _fps;

        public FrameStatsWindowCheck(string screen, GameData gameData, PlayData playData, PlayerService playerService,
            LevelDemandAnalyzer analyzer, DeviceProfileService profiles)
        {
            _screen = screen;
            _gameData = gameData;
            _playData = playData;
            _analyzer = analyzer;
            _profiles = profiles;

            playerService.LevelInitialized.Subscribe(_ => Begin()).AddTo(_disposables);
            playerService.LevelDisposed.Subscribe(_ => Report()).AddTo(_disposables);
        }

        /// <summary> Adds one frame's times, ms, to every window its level frame lies in. </summary>
        public void Sample(double cpu, double gpu)
        {
            if (_windows == null || !_playData.playLevel) return;

            var time = (double)(_playData.frameLevel - FrameRules.MinFrame) / _fps;
            var first = Math.Max(0,
                (int)Math.Ceiling((time - PerformanceRules.WindowSeconds) / PerformanceRules.WindowHopSeconds));
            var last = Math.Min(_windows.Count - 1, (int)Math.Floor(time / PerformanceRules.WindowHopSeconds));
            for (var w = first; w <= last; w++)
            {
                var (start, end) = DemandWindows.Bounds(w);
                if (time < start || time >= end) continue;

                (_cpu[w] ??= new List<double>()).Add(cpu);
                (_gpu[w] ??= new List<double>()).Add(gpu);
            }
        }

        public void Dispose()
        {
            Report();
            _disposables.Dispose();
        }

        private void Begin()
        {
            Report();

            var level = _gameData.Level;
            if (level?.Settings == null || level.Settings.Fps <= 0) return;
            if (_gameData.PlayerInfo.LaunchSource == LaunchSource.MenuBackground) return;

            _windows = _analyzer.AnalyzeWindows(level, ref _gameData.LevelState, _gameData.PlayerTime);
            if (_windows.Count == 0)
            {
                _windows = null;
                return;
            }

            _cpu = new List<double>[_windows.Count];
            _gpu = new List<double>[_windows.Count];
            _fps = level.Settings.Fps;
            _settings = DeviceProfileService.ScoreSettingsOf(_gameData.Settings);
            _level = _gameData.MetaInfo.LevelDirectory?.Name ?? "?";
            ChooseProfile();
        }

        // The device's own measurement even when untrusted: the check asks how well it predicts, not
        // whether a player's score may use it.
        private void ChooseProfile()
        {
            var own = _profiles.Measured;
            if (own?.CpuCoefficients != null && own.GpuCoefficients != null
                                             && own.BenchmarkVersion == PerformanceRules.BenchmarkVersion
                                             && own.DeviceModel == SystemInfo.deviceModel
                                             && own.GpuName == SystemInfo.graphicsDeviceName)
            {
                _profile = own;
                _profileName = own.Trusted ? "own" : "own, untrusted";
                return;
            }

            _profile = _profiles.Active;
            _profileName = _profile == null ? "none" : $"reference {_profiles.Reference}";
        }

        private void Report()
        {
            if (_windows == null) return;

            var predicted = new List<double>(_windows.Count);
            var measured = new List<double>(_windows.Count);
            var starts = new List<float>(_windows.Count);
            double jensenSum = 0d, jensenMax = 0d;

            for (var w = 0; w < _windows.Count; w++)
            {
                if (_cpu[w] == null || _cpu[w].Count < MinWindowFrames) continue;

                var start = DemandWindows.Bounds(w).Start;
                var cpu = BenchmarkMath.Median(_cpu[w]);
                var gpu = BenchmarkMath.Median(_gpu[w]);
                measured.Add(Math.Max(cpu, gpu));
                predicted.Add(_profile == null
                    ? 0d
                    : PerformanceScore.WindowTime(new DemandWindow((float)start, _windows[w]), _profile, _settings));
                starts.Add((float)start);

                var gap = PerformanceValidation.JensenGap(_cpu[w], _gpu[w]);
                jensenSum += gap;
                jensenMax = Math.Max(jensenMax, gap);
            }

            _windows = null;
            if (measured.Count == 0) return;

            var result = PerformanceValidation.Compare(predicted, measured, _settings.TargetFps);
            var line = new StringBuilder($"[frame-stats-check] {_screen} level {_level}, profile {_profileName}, ");
            line.Append($"target {_settings.TargetFps} fps: windows {result.Windows}, ");
            line.Append(double.IsNaN(result.Spearman) ? "spearman n/a, " : $"spearman {result.Spearman:0.###}, ");
            line.Append($"spread {result.MeasuredSpread:0.##} ms{(result.IsFlat ? " (flat)" : string.Empty)}, ");
            line.Append($"peak predicted {result.PredictedPeak:0.##} ms at {starts[result.PredictedPeakIndex]:0.##} s, ");
            line.Append($"measured {result.MeasuredPeak:0.##} ms at {starts[result.MeasuredPeakIndex]:0.##} s, ");
            line.Append($"peak error {result.PeakError:0.###}, band predicted {result.PredictedBand} ");
            line.Append($"measured {result.MeasuredBand}, false hold {(result.FalseHold ? "YES" : "no")}, ");
            line.Append($"jensen mean {jensenSum / measured.Count:0.###} max {jensenMax:0.###} ms, ");
            line.Append(_profile == null ? "no profile to predict with" : result.Passed ? "pass" : "FAIL");
            line.Append($" | hottest predicted {Hottest(predicted, starts)} | hottest measured {Hottest(measured, starts)}");
            BHLogger.Log<FrameStatsWindowCheck>(line.ToString());
        }

        private static string Hottest(List<double> times, List<float> starts)
        {
            var order = new List<int>(times.Count);
            for (var i = 0; i < times.Count; i++) order.Add(i);
            order.Sort((a, b) => times[b].CompareTo(times[a]));

            var text = new StringBuilder();
            for (var i = 0; i < Math.Min(HottestShown, order.Count); i++)
                text.Append($"{(i > 0 ? ", " : "")}{starts[order[i]]:0.##} s {times[order[i]]:0.##} ms");
            return text.ToString();
        }
    }
}
