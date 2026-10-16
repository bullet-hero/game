using System;
using System.Collections.Generic;
using System.Linq;
using BH.SDK.Rules;
using BH.Services.Root.Models;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Launch;
using BH.Services.Shared.Performance;
using BH.Shared.Logging;
using BH.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // Release-build measurement to logcat (development captures inflate the code compared). One per
    // screen, only with --frame-stats. A segment ends when the top view changes or after WindowSeconds;
    // GPU/CPU time from FrameTimingManager (enableFrameTimingStats; zeroes if absent).

    /// <summary> Logs a frame-time summary per top view and per <see cref="WindowSeconds"/>, and one
    /// for the whole screen when it is disposed. </summary>
    public class FrameStatsReporter : ITickable, IDisposable
    {
        private const float WindowSeconds = 30f;

        // Loading a level spends its first frames on one-off work - Burst compiles, shader variants,
        // the first allocation of every pool - which is a load time, not a frame rate.
        private const float WarmupSeconds = 3f;

        // A view shown and hidden within a few frames is a transition, not a workload; its frames are
        // still counted in the screen's total, only its own line is skipped.
        private const int MinSegmentFrames = 30;

        // 20 minutes at 120 fps, so a long soak cannot grow the session list without bound; past it
        // the session total simply stops taking samples and says so.
        private const int MaxSessionSamples = 144_000;

        private readonly string _screen;
        private readonly ViewManager _views;

        private readonly List<float> _segment = new(4096);
        private readonly List<float> _segmentGpu = new(4096);
        private readonly List<float> _segmentCpu = new(4096);
        private readonly List<float> _session = new(16384);
        private readonly List<float> _scratch = new(16384);
        private readonly FrameTiming[] _timing = new FrameTiming[1];

        private float _elapsed;
        private float _segmentElapsed;
        private View _segmentView;
        private bool _segmentStarted;
        private int _segmentIndex;
        private bool _sessionFull;

        // --frame-stats-windows: one line per demand window hop while a level plays, the level frame it
        // ended on and the medians over it, sampled as the stress test samples; the check compares windows.
        private readonly bool _windows;
        private readonly PlayerService _playerService;
        private readonly PlayData _playData;
        private readonly FrameStatsWindowCheck _check;
        private readonly List<float> _hopGpu = new(256);
        private readonly List<float> _hopCpu = new(256);
        private float _hopElapsed;

        public FrameStatsReporter(string screen, ViewManager views, LaunchArgsService launchArgs,
            PlayerService playerService, PlayData playData, GameData gameData, LevelDemandAnalyzer analyzer,
            DeviceProfileService profiles)
        {
            _screen = screen;
            _views = views;
            _windows = launchArgs.Args.FrameStatsWindows;
            _playerService = playerService;
            _playData = playData;
            if (_windows)
                _check = new FrameStatsWindowCheck(screen, gameData, playData, playerService, analyzer, profiles);

            BHLogger.Log<FrameStatsReporter>($"[frame-stats] {_screen}: started, " +
                                             $"target {Application.targetFrameRate} fps, " +
                                             $"vsync {QualitySettings.vSyncCount}, screen {Screen.width}x{Screen.height}, " +
                                             $"display {Screen.currentResolution.refreshRateRatio.value:0.##} Hz " +
                                             $"(max supported {MaxSupportedHz():0.##}), " +
                                             $"frame timing {(FrameTimingManager.IsFeatureEnabled() ? "on" : "off")}");
        }

        /// <summary> The fastest mode the display reports - what a phone's ScreenHz target resolves to,
        /// logged beside the current mode so a panel stuck below it shows in one line. </summary>
        private static double MaxSupportedHz()
        {
            var hz = 0d;
            foreach (var resolution in Screen.resolutions)
                hz = Math.Max(hz, resolution.refreshRateRatio.value);
            return hz;
        }

        public void Tick()
        {
            // Captured every frame, warm-up included: the manager reports the frame a few frames
            // back, and a gap in the capture calls would leave it nothing to report.
            FrameTimingManager.CaptureFrameTimings();

            var delta = Time.unscaledDeltaTime;
            _elapsed += delta;
            if (_elapsed < WarmupSeconds) return;

            var view = TopView();
            if (!_segmentStarted)
            {
                _segmentStarted = true;
                _segmentView = view;
            }
            else if (!ReferenceEquals(view, _segmentView) || _segmentElapsed >= WindowSeconds)
            {
                Flush(view);
            }

            _segment.Add(delta);
            _segmentElapsed += delta;
            if (_session.Count < MaxSessionSamples) _session.Add(delta);
            else _sessionFull = true;

            var timed = FrameTimingManager.GetLatestTimings(1, _timing) == 1;
            if (timed)
            {
                // Milliseconds from the manager; stored as seconds so one summary type reads all three.
                _segmentGpu.Add((float)_timing[0].gpuFrameTime / 1000f);
                _segmentCpu.Add((float)_timing[0].cpuMainThreadFrameTime / 1000f);
            }

            if (_windows) TickWindow(delta, timed);
        }

        // The stress test's sample: the main thread's own work, or the frame interval with no GPU timing.
        private void TickWindow(float delta, bool timed)
        {
            var gpu = timed ? Math.Max(0d, _timing[0].gpuFrameTime) : 0d;
            var cpu = gpu > 0d ? FrameTimingWork.CpuMs(_timing[0]) : delta * 1000d;
            _check.Sample(cpu, gpu);

            if (!_playerService.IsStarted || !_playData.playLevel)
            {
                _hopGpu.Clear();
                _hopCpu.Clear();
                _hopElapsed = 0f;
                return;
            }

            _hopGpu.Add((float)gpu);
            _hopCpu.Add((float)cpu);
            _hopElapsed += delta;
            if (_hopElapsed < PerformanceRules.WindowHopSeconds) return;

            BHLogger.Log<FrameStatsReporter>(
                $"[frame-stats-window] {_screen} frame {_playData.frameLevel} " +
                $"cpu main p50 {Median(_hopCpu):0.00} ms, gpu p50 {Median(_hopGpu):0.00} ms, n {_hopCpu.Count}");

            _hopGpu.Clear();
            _hopCpu.Clear();
            _hopElapsed = 0f;
        }

        private float Median(List<float> values)
        {
            _scratch.Clear();
            _scratch.AddRange(values);
            _scratch.Sort();
            var middle = _scratch.Count / 2;
            return _scratch.Count % 2 == 1 ? _scratch[middle] : (_scratch[middle - 1] + _scratch[middle]) * 0.5f;
        }

        private void Flush(View nextView)
        {
            if (_segment.Count >= MinSegmentFrames)
            {
                _segmentIndex++;
                var frame = FrameTimeSummary.Resolve(_segment, _scratch);
                var gpu = FrameTimeSummary.Resolve(_segmentGpu, _scratch);
                var cpu = FrameTimeSummary.Resolve(_segmentCpu, _scratch);

                BHLogger.Log<FrameStatsReporter>(
                    $"[frame-stats] {_screen} #{_segmentIndex} view {NameOf(_segmentView)} " +
                    $"t={_elapsed:0}s dur={_segmentElapsed:0.0}s: {frame} | " +
                    $"gpu p50 {gpu.MedianMs:0.0} p95 {gpu.P95Ms:0.0} ms, " +
                    $"cpu main p50 {cpu.MedianMs:0.0} p95 {cpu.P95Ms:0.0} ms");
            }

            _segment.Clear();
            _segmentGpu.Clear();
            _segmentCpu.Clear();
            _segmentElapsed = 0f;
            _segmentView = nextView;
        }

        // The LAST entry of the stack is the one shown most recently, i.e. the one on top. A List
        // behind the IEnumerable makes LastOrDefault O(1) and allocation-free; the name is taken only
        // when a line is written, never per frame.
        private View TopView() => _views.StackIsEmpty ? null : _views.Stack.LastOrDefault();

        private static string NameOf(View view) => view == null ? "-" : view.GetType().Name;

        public void Dispose()
        {
            _check?.Dispose();
            Flush(null);

            var summary = FrameTimeSummary.Resolve(_session, _scratch);
            BHLogger.Log<FrameStatsReporter>($"[frame-stats] {_screen} TOTAL t={_elapsed:0}s: " +
                                             $"{summary}" +
                                             (_sessionFull
                                                 ? " (session buffer full, tail not counted)"
                                                 : string.Empty));
        }
    }
}