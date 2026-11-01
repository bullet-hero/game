using System;
using BH.Shared.Logging;
using BH.Shared.Progress;
using UniRx;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Progress
{
    // App-wide on purpose: a level load spans a screen swap, so no view can hold the state; each
    // LoadingScreenView reads it back on build. Sessions nest by COUNTING, not replacing, or the first inner
    // Dispose would end the screen. Why: Assets/Code/Services/Shared/Progress/AGENTS.md

    // It also times what it names (the only place seeing every transition), accumulated PER STAGE and printed
    // when the outermost session closes. Why timing exists: Docs/Issues/LOADING_VOLCANO_HANDOFF.md

    /// <summary> Owns whether a loading screen is up and which stage it names. </summary>
    public class LoadingScreenService : ILoadingProgress, IDisposable
    {
        // static readonly, not const: a const makes the untaken branch UNREACHABLE and warns (CS0162) on the
        // switch's own guard.

        /// <summary> Print one line per finished load, naming what each stage took. </summary>
        private static readonly bool LogStageTimings = true;

        private static readonly LoadingStage[] LoggedStages =
        {
            LoadingStage.Unloading, LoadingStage.Reading, LoadingStage.Validating,
            LoadingStage.Resources, LoadingStage.Building, LoadingStage.Saving, LoadingStage.Creating,
            LoadingStage.Deleting, LoadingStage.Baking, LoadingStage.Exporting, LoadingStage.Importing,
        };

        /// <summary> What <see cref="Progress"/> reads as while no stage offers a number. </summary>
        public const float NoProgress = -1f;

        private readonly Subject<LoadingStage> _changed = new();
        private readonly Subject<float> _progressChanged = new();

        private readonly System.Diagnostics.Stopwatch _clock = new();
        private readonly double[] _stageMs = new double[Enum.GetValues(typeof(LoadingStage)).Length];
        private double _stageStartedMs;

        private int _depth;
        private bool _disposed;
        private IDisposable _screenSession;
        private Action _cancel;

        /// <summary> True while at least one session is open. </summary>
        public bool IsActive => _depth > 0;

        /// <summary> The stage the open session is on, or <see cref="LoadingStage.None"/>. </summary>
        public LoadingStage Stage { get; private set; }

        /// <summary> Fires on every stage change, including the one back to
        /// <see cref="LoadingStage.None"/> when the last session closes. </summary>
        public IObservable<LoadingStage> Changed => _changed;

        // A number is OFFERED by a stage, never demanded: only Baking has an honest halfway point, so this
        // stays negative for an ordinary load. See LoadingStage for why a bar over the rest is a lie.

        /// <summary> How far the current stage has got, in [0, 1], or <see cref="NoProgress"/> when
        /// it has no honest number. </summary>
        public float Progress { get; private set; } = NoProgress;

        /// <summary> Fires whenever <see cref="Progress"/> moves. </summary>
        public IObservable<float> ProgressChanged => _progressChanged;

        /// <summary> Whether the running operation offered a way out of itself. </summary>
        public bool CanCancel => _cancel != null;

        public IDisposable Begin(LoadingStage stage)
        {
            if (_depth == 0) StartTiming();

            _depth++;
            SetStage(stage);
            return new Session(this);
        }

        public void Report(LoadingStage stage)
        {
            // A report with no session open is not an error worth throwing over - it is a service that
            // ran outside a load (a library fetch, a settings write) reporting anyway, which the
            // advisory contract explicitly allows. It just has nowhere to land.
            if (_depth <= 0) return;

            SetStage(stage);
        }

        public void ReportProgress(float normalized)
        {
            // Same advisory contract Report carries: a service reporting outside a load has nowhere
            // to land, and that is not an error worth throwing over.
            if (_depth <= 0 || _disposed) return;

            SetProgress(normalized < 0f ? NoProgress : math.saturate(normalized));
        }

        // A cancel belongs to the OPERATION, so it arrives with its session and leaves with it. Nested ones
        // may each bring one and the innermost wins; closing restores nothing (no such shape exists yet).

        /// <summary> Opens a session the player may abandon. Disposing it clears the offer. </summary>
        public IDisposable Begin(LoadingStage stage, Action cancel)
        {
            var session = Begin(stage);
            SetCancel(cancel);
            return new CancellableSession(this, session);
        }

        /// <summary> Abandons the running operation, if it offered a way to. Idempotent: the offer is
        /// dropped before it is invoked, so a second press cannot cancel twice. </summary>
        public void Cancel()
        {
            var cancel = _cancel;
            if (cancel == null) return;

            SetCancel(null);
            cancel();
        }

        // The one session that is not lexical: opened by `ScopeManager.Load`, closed by the INCOMING screen's
        // entry point, so no `IDisposable` can be threaded. It opens BEFORE the outgoing screen is torn down,
        // where the clock starts: that teardown is the slowest part of leaving a run.

        /// <summary> Opens the loading session that spans a screen swap. </summary>
        public void BeginScreenLoad(LoadingStage stage = LoadingStage.Unloading)
            => BeginScreenLoad(stage, null);

        // This offer outlives every stage inside the swap (nested sessions bring none, see SetCancel), so one
        // Cancel covers a whole level load.

        /// <summary> Opens the loading session that spans a screen swap, offering a way out of it.
        /// </summary>
        public void BeginScreenLoad(LoadingStage stage, Action cancel)
        {
            // A screen that never called `EndScreenLoad` (a scope with no entry point of its own) must
            // not leave the counter above zero forever - the next swap closes it.
            EndScreenLoad();

            _screenSession = Begin(stage);
            if (cancel != null) SetCancel(cancel);
        }

        /// <summary> Closes it. Safe to call when none is open - a screen that starts instantly still
        /// says so, and a scope reached twice must not decrement twice. </summary>
        public void EndScreenLoad()
        {
            if (_screenSession == null) return;

            _screenSession.Dispose();
            _screenSession = null;
        }

        public void Dispose()
        {
            EndScreenLoad();
            _disposed = true;
            _cancel = null;
            _changed.Dispose();
            _progressChanged.Dispose();
        }

        private void SetProgress(float progress)
        {
            if (Mathf.Approximately(Progress, progress)) return;

            Progress = progress;
            _progressChanged.OnNext(progress);
        }

        // The cancel offer changes what the screen SHOWS, so it raises the same signal a stage change does; a
        // redundant redraw costs one comparison, a missed one costs the player the only way out of a bake.
        private void SetCancel(Action cancel)
        {
            if (_cancel == cancel) return;

            _cancel = cancel;
            if (!_disposed) _changed.OnNext(Stage);
        }

        private void SetStage(LoadingStage stage)
        {
            // Same unwind as `BusyGateService.Dispose`: a session released by an async `finally` after quit.
            if (_disposed) return;

            if (Stage == stage) return;

            ChargeElapsedToCurrentStage();

            // A NUMBER NEVER OUTLIVES THE STAGE THAT REPORTED IT. Leaving it standing would show the
            // bake's last percentage over whatever ran next, which reads as that stage being 97% done
            // and stuck.
            SetProgress(NoProgress);

            Stage = stage;
            _changed.OnNext(stage);
        }

        #region Timing

        private void StartTiming()
        {
            Array.Clear(_stageMs, 0, _stageMs.Length);
            _stageStartedMs = 0d;
            _clock.Restart();
        }

        // Charged to the stage that is ENDING, which is why this runs before `Stage` is reassigned
        // and again when the last session closes - a stage nobody moved off would otherwise report
        // nothing at all, and that is usually the slow one.
        private void ChargeElapsedToCurrentStage()
        {
            var now = _clock.Elapsed.TotalMilliseconds;
            var index = (int)Stage;

            if (index >= 0 && index < _stageMs.Length)
                _stageMs[index] += now - _stageStartedMs;

            _stageStartedMs = now;
        }

        private void ReportTimings()
        {
            var total = _clock.Elapsed.TotalMilliseconds;
            _clock.Stop();

            if (!LogStageTimings) return;

            var line = new System.Text.StringBuilder(128);
            foreach (var stage in LoggedStages)
            {
                var ms = _stageMs[(int)stage];
                if (ms < 1d) continue;

                if (line.Length > 0) line.Append(" | ");
                line.Append(stage).Append(' ').Append(ms.ToString("0")).Append(" ms");
            }

            // A load with nothing in it is every ordinary screen swap, and a line per swap would bury
            // the one that matters.
            if (line.Length == 0) return;

            BHLogger.Log<LoadingScreenService>($"{line} | total {total:0} ms");
        }

        #endregion

        private void End()
        {
            if (_depth <= 0)
            {
                BHLogger.LogWarning<LoadingScreenService>("A loading session was closed twice - the " +
                                                          "screen may now hide while an operation is still running.");
                return;
            }

            _depth--;
            if (_depth != 0) return;

            SetCancel(null);
            SetStage(LoadingStage.None);
            ReportTimings();
        }

        // A struct would be cheaper and is wrong here: the handle is handed out as `IDisposable`, so it
        // boxes anyway, and a boxed struct can be disposed twice without the guard above ever seeing
        // the same instance twice.
        private sealed class Session : IDisposable
        {
            private LoadingScreenService _owner;

            public Session(LoadingScreenService owner) => _owner = owner;

            public void Dispose()
            {
                if (_owner == null) return;

                _owner.End();
                _owner = null;
            }
        }

        /// <summary> A session that also owns the offer to abandon it. </summary>
        private sealed class CancellableSession : IDisposable
        {
            private LoadingScreenService _owner;
            private readonly IDisposable _session;

            public CancellableSession(LoadingScreenService owner, IDisposable session)
            {
                _owner = owner;
                _session = session;
            }

            public void Dispose()
            {
                if (_owner == null) return;

                // Cleared BEFORE the session closes: the close is what may drop the depth to zero and
                // blank the screen, and a button surviving that frame is a button that cancels
                // nothing.
                _owner.SetCancel(null);
                _owner = null;
                _session.Dispose();
            }
        }
    }
}
