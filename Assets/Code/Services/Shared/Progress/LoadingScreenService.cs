using System;
using BH.Shared.Logging;
using BH.Shared.Progress;
using UniRx;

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

    /// <summary> Owns whether a loading screen is up and which stage it names. </summary>
    public class LoadingScreenService : ILoadingProgress, IDisposable
    {
        private readonly Subject<LoadingStage> _changed = new();

        private int _depth;
        private bool _disposed;
        private IDisposable _screenSession;

        /// <summary> True while at least one session is open. </summary>
        public bool IsActive => _depth > 0;

        /// <summary> The stage the open session is on, or <see cref="LoadingStage.None"/>. </summary>
        public LoadingStage Stage { get; private set; }

        /// <summary> Fires on every stage change, including the one back to
        /// <see cref="LoadingStage.None"/> when the last session closes. </summary>
        public IObservable<LoadingStage> Changed => _changed;

        public IDisposable Begin(LoadingStage stage)
        {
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

        // THE ONE SESSION THAT IS NOT LEXICAL, hence its own named pair rather than a `using`. A screen
        // swap is opened by `ScopeManager.Load` and closed by the INCOMING screen's entry point - two
        // different classes, with the old screen's container disposed and the new one's built in
        // between, so no `IDisposable` handle can be threaded from one to the other. Putting it on
        // `Load` rather than on each caller is what makes every transition covered, including the app's
        // own boot, without anyone having to remember.

        /// <summary> Opens the loading session that spans a screen swap. </summary>
        public void BeginScreenLoad()
        {
            // A screen that never called `EndScreenLoad` (a scope with no entry point of its own) must
            // not leave the counter above zero forever - the next swap closes it.
            EndScreenLoad();

            _screenSession = Begin(LoadingStage.Reading);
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
            _changed.Dispose();
        }

        private void SetStage(LoadingStage stage)
        {
            // The same unwind `BusyGateService.Dispose` records: a session handed to an async operation
            // is released by that operation's `finally`, which on quit runs after the root scope
            // disposed this service. Nobody is listening to a dead screen, so the stage change it would
            // have announced is dropped rather than thrown over.
            if (_disposed) return;

            if (Stage == stage) return;

            Stage = stage;
            _changed.OnNext(stage);
        }

        private void End()
        {
            if (_depth <= 0)
            {
                BHLogger.LogWarning<LoadingScreenService>("A loading session was closed twice - the " +
                                                          "screen may now hide while an operation is still running.");
                return;
            }

            _depth--;
            if (_depth == 0) SetStage(LoadingStage.None);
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
    }
}