using System;
using System.Collections.Generic;
using BH.Shared.Logging;
using BH.Shared.Utils;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Root.Services
{
    // A RELEASE-BUILD MEASUREMENT, and that is the whole reason it exists beside the profiler. The
    // captures in `Docs/Issues/CAMERA_LETTERBOX_HISTORY.md` come from development builds with the
    // profiler attached, which inflates exactly the managed, marker-dense code being compared, and a
    // 2000-frame capture is 40 seconds - too short to see a phone heat up and throttle. This logs from
    // the build a player runs, for as long as it runs, to logcat.
    //
    // ONE PER SCREEN, registered by `RootChildLifetimeScope` only when `--frame-stats` was passed, so
    // an ordinary launch has no instance at all. Per screen is what makes the editor and the game
    // comparable inside one session: each line names its screen, and each screen's total is logged
    // when it is left.
    //
    // THE WINDOW LINES CARRY THE ELAPSED TIME, because the question they answer is whether the same
    // path gets slower the longer it runs. A median that climbs window after window on an unchanged
    // level section is heat, not code.

    /// <summary> Logs a frame-time summary every <see cref="WindowSeconds"/> and one for the whole
    /// screen when it is disposed. </summary>
    public class FrameStatsReporter : ITickable, IDisposable
    {
        private const float WindowSeconds = 30f;

        // Loading a level spends its first frames on one-off work - Burst compiles, shader variants,
        // the first allocation of every pool - which is a load time, not a frame rate.
        private const float WarmupSeconds = 3f;

        // 20 minutes at 120 fps, so a long soak cannot grow the session list without bound; past it
        // the session total simply stops taking samples and says so.
        private const int MaxSessionSamples = 144_000;

        private readonly string _screen;
        private readonly string _cameraPath;

        private readonly List<float> _window = new(4096);
        private readonly List<float> _session = new(16384);
        private readonly List<float> _scratch = new(16384);

        private float _elapsed;
        private float _windowElapsed;
        private int _windowIndex;
        private bool _sessionFull;

        public FrameStatsReporter(string screen, LaunchArgsService launch)
        {
            _screen = screen;
            _cameraPath = launch.Args.CameraPath?.ToString() ?? "Offscreen (default)";

            BHLogger.Log<FrameStatsReporter>($"[frame-stats] {_screen}: started, camera path {_cameraPath}, " +
                                             $"target {Application.targetFrameRate} fps, " +
                                             $"vsync {QualitySettings.vSyncCount}, screen {Screen.width}x{Screen.height}");
        }

        public void Tick()
        {
            var delta = Time.unscaledDeltaTime;
            _elapsed += delta;
            if (_elapsed < WarmupSeconds) return;

            _window.Add(delta);
            if (_session.Count < MaxSessionSamples) _session.Add(delta);
            else _sessionFull = true;

            _windowElapsed += delta;
            if (_windowElapsed < WindowSeconds) return;

            _windowIndex++;
            var summary = FrameTimeSummary.Resolve(_window, _scratch);
            BHLogger.Log<FrameStatsReporter>($"[frame-stats] {_screen} window {_windowIndex} " +
                                             $"t={_elapsed:0}s camera {_cameraPath}: {summary}");

            _window.Clear();
            _windowElapsed = 0f;
        }

        public void Dispose()
        {
            var summary = FrameTimeSummary.Resolve(_session, _scratch);
            BHLogger.Log<FrameStatsReporter>($"[frame-stats] {_screen} TOTAL t={_elapsed:0}s " +
                                             $"camera {_cameraPath}: {summary}" +
                                             (_sessionFull ? " (session buffer full, tail not counted)" : string.Empty));
        }
    }
}
