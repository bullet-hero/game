using System;
using System.Threading;
using System.Threading.Tasks;
using BH.Services.Shared.Build;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace BH.Specifics.Steam
{
    // THE WHOLE STEAM CLIENT LIFECYCLE, and it is deliberately two calls. Nothing in this build asks
    // Steam anything that is not answered synchronously on the spot, so `Init` and `Shutdown` are
    // the entire contract; the moment the first ASYNCHRONOUS API lands - a workshop query, a
    // download, an achievement - this gains `RunCallbacks` on a tick and `asyncCallbacks` becomes a
    // real decision instead of a default. It is written as one small type so that day changes one
    // file rather than finding a `SteamClient.Init` scattered through a screen.
    //
    // `asyncCallbacks: false` AND THE PUMP THAT OWES IT. Facepunch's `true` spawns a dispatcher of
    // its own on a background thread, which would resume a workshop query off the main thread; ours
    // is a per-frame `RunCallbacks` on the player loop instead, so every continuation lands where
    // Unity APIs are legal. It runs for the WHOLE session rather than only while a query is in
    // flight: the queue it drains is not only ours - Steam puts its own housekeeping through it,
    // and a queue nobody reads between two browser openings is a client being ignored by a game it
    // believes is talking to it. It used to run inside `AwaitPumped` alone, on the argument that
    // nothing subscribes to a callback; that argument was about OUR subscriptions and never about
    // Steam's own traffic.
    //
    // IT IS INITIALIZED LAZILY, ON THE FIRST QUESTION, and that is ordering rather than taste:
    // `RootScope.BuildLevelSources` needs the workshop folder while the container is still being
    // BUILT, and every VContainer `IInitializable` runs after that. A boot-time hook would have to
    // find the app id before the scene carrying the spec has loaded.
    //
    // IT TRIES EXACTLY ONCE PER SESSION. A client that was not running when the game started is not
    // going to have appeared by the next call in the same frame, and retrying would turn one honest
    // warning into one per caller.
    //
    // "PER SESSION" IS WHY `ResetForSession` EXISTS, and it is not defensive tidying. With Enter
    // Play Mode's domain reload disabled - which this project runs with - these statics survive
    // leaving Play mode, so the one-shot guard would span every later session: the second run and
    // all after it return `false` from the early exit having logged NOTHING, and the only line left
    // on screen is a caller's "cannot resolve", with its cause erased by Clear on Play. That is
    // exactly the shape a silent failure takes, and it cost a session to trace.
    //
    // The reset asks `SteamClient` rather than assuming: a client still valid means "keep both
    // flags", anything else means "try again, and say so this time".
    //
    // IN THE EDITOR THE CLIENT DIES WITH THE PLAY SESSION, not with the Editor. `Application.quitting`
    // fires only when the EDITOR quits, and Steam counts the process that called Init as the running
    // game - so a client left up after Play mode kept the Unity Editor listed as "running" in Steam
    // for the rest of the day, and Steam's own Stop button then killed the Editor. Leaving Play mode
    // is therefore a shutdown there (`OnPlayModeChanged`), and the next session initializes afresh.

    /// <summary> Brings the Steam client up, once, and puts it down on quit. </summary>
    public static class SteamRuntime
    {
        private static bool _attempted;
        private static bool _initialized;
        private static CancellationTokenSource _pump;

        // SubsystemRegistration rather than BeforeSceneLoad: it is the first hook of a Play session
        // and runs before `SteamWorkshopFolder.Install`, so the guard is already correct by the time
        // anything can ask a question. Both hooks run whether or not the domain was reloaded, which
        // is the whole point - with a reload these flags were false anyway and this changes nothing.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            _initialized = SteamClient.IsValid;
            _attempted = _initialized;

            // SUBSCRIBED HERE RATHER THAN AFTER A SUCCESSFUL Init, AND UNCONDITIONALLY, because
            // `Application.quitting` is an ordinary multicast delegate: an exception thrown by an
            // earlier handler abandons the rest of the list, and subscribing lazily - on the first
            // question, i.e. when a level browser first opens - put this LAST behind ScopeManager
            // tearing a whole screen down and StatisticsService writing to disk. Shutdown itself is
            // a no-op while `_initialized` is false, so being early costs a returned call and
            // guarantees the one teardown a player build ever performs actually happens.
            //
            // `-=` first: with Enter Play Mode's domain reload disabled these statics outlive a Play
            // session, so a plain `+=` would stack one subscription per run.
            Application.quitting -= Shutdown;
            Application.quitting += Shutdown;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif

            // THE PUMP IS RESTARTED, NOT MERELY STOPPED, for a client that is still valid here -
            // `EnsureInitialized` takes its early exit for it and never reaches StartPump, while the
            // previous session's loop went with that session's player loop. The Editor now shuts the
            // client down on leaving Play mode, so this branch is the safety net for whatever else
            // might leave one up, rather than the ordinary path.
            if (_initialized) StartPump();
            else
            {
                _pump?.Cancel();
                _pump?.Dispose();
                _pump = null;
            }
        }

        /// <summary> Whether Steam is up and still answering. False is an ordinary state: the player
        /// launched the executable directly, or the client is not installed. </summary>
        public static bool IsRunning => _initialized && SteamClient.IsValid;

        /// <summary> Initializes Steam for <paramref name="appId"/> if it has not been tried yet,
        /// and reports whether Steam can be asked anything. Never throws. </summary>
        public static bool EnsureInitialized(uint appId)
        {
            if (_attempted) return IsRunning;
            _attempted = true;

            if (appId == BuildSpec.NoSteamAppId)
            {
                BHLogger.LogWarning(
                    "This is a Steam build whose BuildSpec carries no SteamAppId, so the Steam " +
                    "client cannot be initialized. Author it on the spec for this platform.",
                    null, nameof(SteamRuntime));
                return false;
            }

            try
            {
                SteamClient.Init(appId, asyncCallbacks: false);
            }
            catch (Exception exception)
            {
                // Caught wide on purpose: Facepunch throws for a client that is not running, for a
                // wrong app id and for a missing native library, and the game boots regardless of
                // which - it simply has no Steam features.
                BHLogger.LogWarning(
                    $"Steam client did not initialize for app {appId} ({exception.Message}). " +
                    "Steam features are off for this session.", null, nameof(SteamRuntime));
                return false;
            }

            _initialized = true;

            // THE SUCCESS IS LOGGED, not only the failures, and that is a diagnosis cost paid once.
            // Every branch above says why it gave up, so silence used to mean either "it worked" or
            // "nothing ever asked" - two states that look identical in a player log and take a read
            // of the call graph to tell apart. It is one line per session.
            BHLogger.Log($"Steam client initialized for app {appId}.", null, nameof(SteamRuntime));

            StartPump();
            return true;
        }

        // ONE `RunCallbacks` PER FRAME FOR AS LONG AS THE CLIENT IS UP - see the header for why it is
        // not `asyncCallbacks: true` and not scoped to a query. It is a `UniTask` loop rather than an
        // `ITickable` or a GameObject because this assembly is reached by nothing: `RootScope` cannot
        // name a type that exists in one build of twelve, so there is no container to register into.
        //
        // The token is the session's, cancelled by both ends - `Shutdown` and `ResetForSession` - so
        // a loop can never outlive the client it pumps, which under a disabled domain reload would
        // mean calling into a shut-down native library.
        private static void StartPump()
        {
            _pump?.Cancel();
            _pump?.Dispose();
            _pump = new CancellationTokenSource();

            PumpAsync(_pump.Token).Forget();
        }

        private static async UniTaskVoid PumpAsync(CancellationToken token)
        {
            // SuppressCancellationThrow rather than a catch: leaving Play mode cancels this while it
            // is suspended, and an OperationCanceledException out of a forgotten task is logged by
            // UniTask as an unhandled one.
            while (_initialized && !token.IsCancellationRequested)
            {
                SteamClient.RunCallbacks();
                if (await UniTask.Yield(PlayerLoopTiming.Update, token).SuppressCancellationThrow()) return;
            }
        }

        // IT NO LONGER PUMPS ANYTHING ITSELF - `PumpAsync` does, every frame, for the whole session.
        // Calling `RunCallbacks` here as well would drain the same queue twice in one frame, which is
        // harmless and is exactly the "two answers to one question" the header refuses. What is left
        // is a plain await on the player loop, kept as its own method because the caller's contract -
        // one Steamworks `Task`, the caller's token, a faulted task throwing as it normally would -
        // is worth naming, and because a Steamworks task completes on Steam's schedule rather than on
        // an awaiter Unity understands.

        /// <summary> Awaits a Steamworks task on the player loop, while Steam's callbacks are being
        /// pumped. Cancellation is the caller's token, and a faulted task throws as it normally
        /// would. </summary>
        public static async UniTask<T> AwaitPumped<T>(Task<T> task, CancellationToken token)
        {
            while (!task.IsCompleted)
                await UniTask.Yield(PlayerLoopTiming.Update, token);

            return await task;
        }

#if UNITY_EDITOR
        // ExitingPlayMode rather than EnteredEditMode: the session's objects are still alive, so
        // nothing that asks Steam during its own teardown finds the client already gone.
        private static void OnPlayModeChanged(UnityEditor.PlayModeStateChange change)
        {
            if (change != UnityEditor.PlayModeStateChange.ExitingPlayMode) return;

            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            Shutdown();
        }
#endif

        private static void Shutdown()
        {
            Application.quitting -= Shutdown;
            if (!_initialized) return;

            _initialized = false;

            // Before the native shutdown, or the loop's next tick calls into a library that is gone.
            _pump?.Cancel();
            _pump?.Dispose();
            _pump = null;

            SteamClient.Shutdown();
            BHLogger.Log("Steam client shut down.", null, nameof(SteamRuntime));
        }
    }
}