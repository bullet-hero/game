using System;
using System.Collections.Generic;
using System.Threading;
using BH.SDK.Models;
using BH.SDK.Models.Device;
using BH.SDK.Models.Meta;
using BH.SDK.Models.Primitives;
using BH.SDK.Rules;
using BH.SDK.Utils.Performance;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Root.ViewsUnmanaged;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Performance;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using Cysharp.Threading.Tasks;
using UniRx;
using UnityEngine.UIElements;

namespace BH.Services.Root.Views
{
    // The world has to be visible while the stress test draws, and the settings screen covers it
    // (`covers-world`), so the whole screen is hidden for the run; the window says what to do before it
    // and what it found after.

    /// <summary> The Graphics tab's "measure this device" button and what the last measurement said. </summary>
    public sealed class DevicePerformanceSection : IDisposable
    {
        private const string Prefix = "settings_graphics-performance_";

        // The demo level the suggested preset is judged on.
        private static readonly LevelId DemoLevelId = new("18df5f61-3aa4-4812-bf69-d357f2201bc3");

        private readonly VisualElement _screen;
        private readonly Button _measure;
        private readonly Label _result;
        private readonly DeviceBenchmarkService _benchmark;
        private readonly BenchmarkWindowView _window;
        private readonly DeviceProfileService _profiles;
        private readonly LevelsCache _levels;
        private readonly LevelsExplorer _explorer;
        private readonly GameData _gameData;
        private readonly ControlService _controls;
        private readonly ILocalizedText _text;
        private readonly CompositeDisposable _disposables = new();

        private CancellationTokenSource _cancellation;
        private string _outcome;

        public DevicePerformanceSection(VisualElement screen, DeviceBenchmarkService benchmark,
            BenchmarkWindowView window, DeviceProfileService profiles, LevelsCache levels, LevelsExplorer explorer,
            GameData gameData, ControlService controls, ILocalizedText text)
        {
            _screen = screen;
            _benchmark = benchmark;
            _window = window;
            _profiles = profiles;
            _levels = levels;
            _explorer = explorer;
            _gameData = gameData;
            _controls = controls;
            _text = text;

            _measure = screen.Q<Button>("graphics-performance-measure");
            _result = screen.Q<Label>("graphics-performance-result");

            _measure?.SubscribeCallback<ClickEvent>(_ => Measure().Forget()).AddTo(_disposables);
            _profiles.Changed.Subscribe(_ => Refresh()).AddTo(_disposables);
            _text.LanguageChanged.Subscribe(_ => Refresh()).AddTo(_disposables);
        }

        /// <summary> Rewrites the button and the result line from the current profile. </summary>
        public void Refresh()
        {
            if (_measure != null) _measure.text = _text.GetOr(Prefix + "measure", "Measure This Device");
            if (_result != null) _result.text = Describe();
        }

        public void Dispose()
        {
            _cancellation?.Cancel();
            _cancellation?.Dispose();
            _disposables.Dispose();
        }

        private async UniTaskVoid Measure()
        {
            if (_benchmark.IsRunning) return;

            _cancellation?.Dispose();
            _cancellation = new CancellationTokenSource();
            var token = _cancellation.Token;
            if (!await _window.AskStartAsync(token)) return;

            do
            {
                _screen.style.display = DisplayStyle.None;
                BenchmarkResult result;
                try
                {
                    result = await _benchmark.RunAsync(token);
                }
                finally
                {
                    _screen.style.display = StyleKeyword.Null;
                }

                _outcome = Outcome(result);
                if (token.IsCancellationRequested) return;

                // The cache fills only when a browser opens, and the preset and the counts read it.
                await _explorer.Fetch(token);
                Refresh();
            } while (await _window.ShowResultAsync(ResultOf(), token));
        }

        private string Outcome(BenchmarkResult result) => result switch
        {
                BenchmarkResult.LevelOpen => _text.GetOr(Prefix + "level-open",
                    "Close the open level and measure from the main menu"),
                BenchmarkResult.Failed => _text.GetOr(Prefix + "failed", "The measurement failed. The log has the details"),
                BenchmarkResult.Busy => _text.GetOr(Prefix + "busy", "Something else is being saved. Try again in a moment"),
                BenchmarkResult.Cancelled => _text.GetOr(Prefix + "cancelled", "Measurement stopped. Nothing was saved"),
                BenchmarkResult.TimedOut => _text.GetOr(Prefix + "timed-out",
                    "The measurement ran out of time and was stopped. Nothing was saved"),
                _ => null,
            };

        // A failed run says why; a finished one shows how the demo level runs, what limits the device, the
        // preset, and where the player's own levels fall.
        private BenchmarkWindowResult ResultOf()
        {
            var measured = _profiles.Measured;
            if (!string.IsNullOrEmpty(_outcome) || measured == null)
                return new BenchmarkWindowResult { Headline = _outcome ?? Describe() };

            var demo = DemoDemand();
            var score = demo == null ? ScoreResult.Unknown : _profiles.Score(demo, _gameData.Settings);
            var headline = score.Known
                ? _text.Get(Prefix + "demo", PerformanceText.Band(_text, score.Band))
                : PerformanceText.Bound(_text, measured.GpuBase > measured.CpuBase);
            var details = new List<string> { measured.DeviceModel + " / " + measured.GpuName };
            if (score.Known) details.Add(PerformanceText.Bound(_text, score.GpuBound));
            details.Add(Suggestion());

            return new BenchmarkWindowResult
            {
                Band = score.Band,
                Headline = headline,
                Details = string.Join("\n", details),
                LevelCounts = LevelCounts(),
                Advice = Advice(measured.Trusted),
            };
        }

        private int[] LevelCounts()
        {
            var counts = new int[(int)PerformanceBand.DoesNotHold + 1];
            var any = false;
            foreach (var info in _levels.List)
            {
                if (info.Meta == null) continue;

                counts[(int)_profiles.BandOf(info.Meta, _gameData.Settings)]++;
                any = true;
            }

            return any ? counts : null;
        }

        // The Editor measures itself, many times slower than a build: said first, it outweighs the rest.
        private string Advice(bool trusted)
        {
            var lines = new List<string>(2);
            if (UnityEngine.Application.isEditor)
                lines.Add(_text.GetOr(Prefix + "editor",
                    "Measured inside the Unity Editor, which runs much slower than the game: a build scores lighter"));
            if (!trusted) lines.Add(Untrusted());
            return lines.Count == 0 ? null : string.Join("\n", lines);
        }

        private string Untrusted() => _text.GetOr(Prefix + "untrusted",
            "The measurement was unsteady, so scores may be less exact. Close other apps and measure again");

        private string Describe()
        {
            if (!string.IsNullOrEmpty(_outcome)) return _outcome;
            if (_benchmark.IsRunning) return _text.GetOr(Prefix + "measuring", "Measuring");

            var measured = _profiles.Measured;
            if (measured == null)
                return _text.GetOr(Prefix + "not-measured",
                    "Not measured yet. Scores use the reference device of this platform");

            var lines = new List<string> { PerformanceText.Bound(_text, measured.GpuBase > measured.CpuBase) };
            lines.Add(Suggestion());
            if (!measured.Trusted) lines.Add(Untrusted());
            return string.Join("\n", lines);
        }

        // The richest preset at which the demo level still holds; a preset that would not change anything
        // the score reads is judged the same as its neighbour, which is why the order matters.
        private string Suggestion()
        {
            var demand = DemoDemand();
            if (demand == null)
                return _text.GetOr(Prefix + "no-suggestion", "No suggestion yet: the demo level has not been measured");

            var presets = QuickSetupPresets.Performance(_controls.Platform);
            for (var i = presets.Count - 1; i >= 0; i--)
            {
                var trial = _gameData.Settings.Copy();
                presets[i].Apply(trial);
                var score = _profiles.Score(demand, trial);
                if (!score.Known || score.Score >= PerformanceRules.ScoreWarning) continue;

                return _text.GetOr(Prefix + "suggested", "Suggested preset") + ": " + _text.Get(presets[i].CaptionKey);
            }

            return _text.GetOr(Prefix + "no-preset", "Even the lightest preset is tight on this device");
        }

        private LevelDemand DemoDemand()
        {
            foreach (var info in _levels.List)
            {
                var meta = info.Meta;
                if (meta != null && meta.LevelId == DemoLevelId && LevelDemand.IsCurrent(meta.LevelDemand))
                    return meta.LevelDemand;
            }

            return null;
        }
    }
}
