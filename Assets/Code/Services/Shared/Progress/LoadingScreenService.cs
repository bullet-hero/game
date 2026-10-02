using System;
using BH.Shared.Logging;
using BH.Shared.Progress;
using UniRx;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Services.Shared.Progress
{
    // APP-WIDE ON PURPOSE, AND THAT IS THE WHOLE MECHANISM. A level load spans a screen swap: the menu
    // panel is destroyed the moment `ScopeManager.Load` is called, and the incoming screen's panel is
    // built one or more frames later (see `RootChildLifetimeScope`). No view can hold the state across
    // that, so the state lives here and every screen's `LoadingScreenView` reads it back on build -
    // which is what makes a loading screen appear on the NEW screen without anyone pushing it there.
    //
    // Sessions nest by COUNTING rather than by replacing, because one player-visible operation is
    // several nested ones in code: `ScopeManager.Load` opens the outer session, `LevelLoaderService`
    // opens `Reading` and `Validating` inside it, and `PlayerService` reports `Resources` after that.
    // Replacing would end the screen at the first inner Dispose, half a second into a five-second load.

    // IT ALSO TIMES WHAT IT NAMES, and that is here rather than in each caller because this is the
    // only place that sees every transition of every load, including the ones that span a screen
    // swap. "A heavy level takes a minute" was investigated twice from the source alone before
    // anyone measured which stage the minute was in - see Docs/issues/LOADING_VOLCANO_HANDOFF.md.
    //
    // Accumulated PER STAGE rather than per transition, since one load legitimately visits a stage
    // more than once, and printed as one line when the outermost session closes. A Stopwatch and an
    // array of doubles per load is not a cost worth gating behind a build symbol - the const is
    // there to silence the line, not to remove the measurement.

    /// <summary> Owns whether a loading screen is up and which stage it names. </summary>
    public class LoadingScreenService : ILoadingProgress, IDisposable
    {
        // static readonly rather than const, and that is the whole reason: a const makes whichever
        // branch it is not taking UNREACHABLE, so the compiler warns (CS0162) on the switch's own
        // guard in every position but one - a switch that has to be flipped to be read cannot also
        // be the thing that breaks a clean build.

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

        // A NUMBER IS OFFERED BY A STAGE, NEVER DEMANDED OF ONE. Every stage but Baking is one sweep
        // with no honest halfway point, so they never call ReportProgress and this stays negative for
        // the whole of an ordinary load - which is what keeps the screen looking exactly as it did
        // before this existed. See LoadingStage's own header for why a bar over the rest is a lie.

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

        // A CANCEL IS A PROPERTY OF THE OPERATION, NOT OF THE SCREEN, so it arrives with the session
        // that opened it and leaves with it - there is no way to be left showing a button that
        // cancels something already finished. Nested sessions may each bring their own; the innermost
        // one wins, which is the same rule the stage follows, and closing it restores nothing because
        // an operation whose inner step is cancellable and whose outer step is not is a shape nothing
        // here has. If one appears, this is where it would be stacked rather than replaced.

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

        // THE ONE SESSION THAT IS NOT LEXICAL, hence its own named pair rather than a `using`. A screen
        // swap is opened by `ScopeManager.Load` and closed by the INCOMING screen's entry point - two
        // different classes, with the old screen's container disposed and the new one's built in
        // between, so no `IDisposable` handle can be threaded from one to the other. Putting it on
        // `Load` rather than on each caller is what makes every transition covered without anyone
        // having to remember.
        //
        // IT OPENS BEFORE THE OUTGOING SCREEN IS TORN DOWN, which is also where the clock starts:
        // unloading a screen takes its whole container with it - a loaded level included - and that is
        // the slowest part of leaving a run. Opening it after the teardown, as this used to, both hid
        // the wait it exists to cover and left it out of every number reported below.

        /// <summary> Opens the loading session that spans a screen swap. </summary>
        public void BeginScreenLoad(LoadingStage stage = LoadingStage.Unloading)
            => BeginScreenLoad(stage, null);

        // THE SWAP'S OFFER OUTLIVES EVERY STAGE INSIDE IT, which is what makes one Cancel cover a
        // whole level load. The stages a load walks through - Reading, Resources, Building - each
        // open a NESTED session and none of them brings a cancel of its own, and a nested session
        // that offers nothing leaves the outer offer standing (see SetCancel's header). So the button
        // appears once, when the swap starts, and stays until the incoming screen lowers the screen.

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

        // The cancel offer changes what the screen SHOWS, so it raises the same signal a stage change
        // does rather than a second one nobody would remember to subscribe to. A view redrawing itself
        // on a stage it has already drawn costs one comparison; a view that never hears about the
        // button appearing costs the player the only way out of a bake.
        private void SetCancel(Action cancel)
        {
            if (_cancel == cancel) return;

            _cancel = cancel;
            if (!_disposed) _changed.OnNext(Stage);
        }

        private void SetStage(LoadingStage stage)
        {
            // The same unwind `BusyGateService.Dispose` records: a session handed to an async operation
            // is released by that operation's `finally`, which on quit runs after the root scope
            // disposed this service. Nobody is listening to a dead screen, so the stage change it would
            // have announced is dropped rather than thrown over.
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