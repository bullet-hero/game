using System;
using System.Collections.Generic;
using System.Text;
using BH.SDK.Generators.Performance;
using BH.Services.Root.Services;
using BH.Shared.Extensions;
using BH.Shared.Localization;
using SimpleUITK;
using UniRx;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer.Unity;

namespace BH.Services.Root.ViewsUnmanaged
{
    // Words come from the table; numbers, units and R² stay as they are (Docs/Architecture/LOCALIZATION.md,
    // section 9a). Text at 10 Hz for StatsOverlayView's reason.

    /// <summary> The stress test's readout, top right while it runs: the stage, the stress level playing, the
    /// last medians, the time against the limit, and every finished check. Stop cancels the run. </summary>
    public class BenchmarkOverlayView : View, IInitializable, ITickable
    {
        private const string Prefix = "settings_graphics-benchmark_";
        private const string StopKey = "settings_graphics-performance_stop";
        private const float RefreshInterval = 0.1f;

        private readonly DeviceBenchmarkService _benchmark;
        private readonly ILocalizedText _text;
        private readonly Label _statusTitle;
        private readonly Label _status;
        private readonly Label _resultsTitle;
        private readonly Label _results;
        private readonly Button _stop;
        private readonly StringBuilder _builder = new(512);
        private readonly CompositeDisposable _disposables = new();

        private float _sinceRefresh;
        private int _shownResults = -1;

        public BenchmarkOverlayView(DeviceBenchmarkService benchmark, ILocalizedText text, VisualElement root)
            : base(root, ManagedMode.View)
        {
            _benchmark = benchmark;
            _text = text;

            _statusTitle = root.Q<Label>("benchmark-status-title");
            _status = root.Q<Label>("benchmark-status");
            _resultsTitle = root.Q<Label>("benchmark-results-title");
            _results = root.Q<Label>("benchmark-results");
            _stop = root.Q<Button>("benchmark-stop");
        }

        protected override bool DetachWhenHidden => true;

        protected override void InitializeImpl()
        {
            base.InitializeImpl();

            _stop.SubscribeCallback<ClickEvent>(_ => _benchmark.Cancel()).AddTo(_disposables);
            _benchmark.RunningChanged.Subscribe(OnRunningChanged).AddTo(_disposables);
            SetVisible(false);
        }

        protected override void DisposeImpl()
        {
            base.DisposeImpl();
            _disposables.Dispose();
        }

        public void Tick()
        {
            if (!IsVisible) return;

            _sinceRefresh += Time.unscaledDeltaTime;
            if (_sinceRefresh < RefreshInterval) return;
            _sinceRefresh = 0f;

            Refresh();
        }

        // The language cannot change mid-run (the settings screen is hidden), so the fixed words are read
        // here.
        private void OnRunningChanged(bool running)
        {
            if (running)
            {
                _statusTitle.text = Word("title", "Stress Test");
                _resultsTitle.text = Word("results", "Results");
                _stop.text = _text.GetOr(StopKey, "Stop");
                _shownResults = -1;
                _sinceRefresh = RefreshInterval;
            }

            SetVisible(running);
        }

        private void Refresh()
        {
            var status = _benchmark.Status;

            _builder.Clear();
            _builder.Append(_text.Get(EnumKeys.Key(status.Stage)));
            if (status.Stage == BenchmarkStage.Sweep)
            {
                _builder.Append(' ').Append(status.Sweep).Append('/').Append(status.Sweeps).Append(": ");
                _builder.Append(_text.Get(EnumKeys.Key(status.Dimension)));
            }

            _builder.Append('\n').Append(Word("level", "Level")).Append(' ');
            _builder.Append(status.Step).Append(" / ").Append(status.Steps);
            _builder.Append('\n');
            AppendPoint(status.Point);
            _builder.Append('\n').Append(_text.Get(EnumKeys.Key(status.Phase)));
            if (status.Frames > 0) _builder.Append(' ').Append(status.Frame).Append(" / ").Append(status.Frames);
            _builder.Append('\n').Append(Word("load", "Load time")).Append(' ');
            _builder.Append(status.LoadMs.ToString("0")).Append(" ms");
            if (status.LastPoint.Count > 0)
            {
                _builder.Append('\n').Append(Word("last", "Last")).Append(": ");
                AppendPoint(status.LastPoint);
                _builder.Append("\nCPU ").Append(status.LastCpuMs.ToString("0.00"));
                _builder.Append(", GPU ").Append(status.LastGpuMs.ToString("0.00")).Append(" ms");
            }

            _builder.Append('\n').Append(Word("target", "Target")).Append(' ').Append(status.TargetFps).Append(" fps");
            _builder.Append('\n').Append(Word("budget", "Budget")).Append(' ');
            _builder.Append(status.BudgetMs.ToString("0.00")).Append(" ms");
            _builder.Append('\n').Append(status.GpuTiming
                ? Word("gpu-time-on", "GPU time measured")
                : Word("gpu-time-off", "No GPU time, frame interval only"));
            _builder.Append('\n').Append(Word("time", "Time")).Append(' ');
            _builder.Append(status.ElapsedSeconds.ToString("0.0")).Append(" / ");
            _builder.Append(status.LimitSeconds.ToString("0")).Append(" s");
            _status.text = _builder.ToString();

            // The results only grow: rebuilt when one is added, not at 10 Hz.
            if (_shownResults == status.Results.Count) return;
            _shownResults = status.Results.Count;
            _builder.Clear();
            foreach (var line in status.Results)
            {
                if (_builder.Length > 0) _builder.Append('\n');
                AppendResult(line);
            }

            _results.text = _builder.Length == 0 ? "-" : _builder.ToString();
        }

        private void AppendResult(BenchmarkResultLine line)
        {
            switch (line.Kind)
            {
                case BenchmarkResultKind.Base:
                    _builder.Append(_text.Get(EnumKeys.Key(BenchmarkStage.EmptyLevel)));
                    _builder.Append(": CPU ").Append(line.First.ToString("0.00"));
                    _builder.Append(", GPU ").Append(line.Second.ToString("0.00")).Append(" ms");
                    return;
                case BenchmarkResultKind.Sweep:
                    _builder.Append(_text.Get(EnumKeys.Key(line.Dimension)));
                    _builder.Append(": R² ").Append(line.First.ToString("0.00"));
                    _builder.Append(", +").Append(line.Second.ToString("0.0")).Append(" ms, ");
                    break;
                case BenchmarkResultKind.Drift:
                    _builder.Append(Word("drift", "Thermal drift")).Append(' ');
                    _builder.Append(line.First.ToString("0.00")).Append(", ");
                    break;
                case BenchmarkResultKind.Mix:
                    _builder.Append(Word("mix", "Mix")).Append(' ').Append(line.Index).Append(": ");
                    if (line.Verdict != BenchmarkVerdict.NotMeasured)
                        _builder.Append((line.First * 100d).ToString("0")).Append("%, ");
                    break;
                case BenchmarkResultKind.AreaFactors:
                    _builder.Append(_text.Get(EnumKeys.Key(BenchmarkStage.AntiAliasing))).Append(": ");
                    AppendFactors(line.Factors);
                    return;
                case BenchmarkResultKind.Profile:
                    _builder.Append(line.Verdict == BenchmarkVerdict.Pass
                        ? Word("trusted", "Profile trusted")
                        : Word("untrusted", "Profile not trusted"));
                    return;
                default:
                    throw new ArgumentOutOfRangeException(nameof(line), line.Kind, null);
            }

            _builder.Append(_text.Get(EnumKeys.Key(line.Verdict)));
        }

        private void AppendFactors(float[] factors)
        {
            if (factors == null) return;
            for (var i = 0; i < factors.Length; i++)
            {
                if (i > 0) _builder.Append(" / ");
                _builder.Append(factors[i].ToString("0.##"));
            }
        }

        private void AppendPoint(List<StressPart> parts)
        {
            for (var i = 0; i < parts.Count; i++)
            {
                if (i > 0) _builder.Append(" + ");
                _builder.Append(_text.Get(EnumKeys.Key(parts[i].Dimension))).Append(' ').Append(parts[i].Units);
            }
        }

        private string Word(string key, string fallback) => _text.GetOr(Prefix + key, fallback);
    }
}