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
    // `Init`/`Shutdown`, ONE attempt per session; `asyncCallbacks: false` with a per-frame `RunCallbacks`
    // pump for the whole session. ResetForSession is load-bearing (disabled domain reload). In the Editor the
    // client dies with the Play session. Why: BUILD_SPECIFICATIONS.md

    /// <summary> Brings the Steam client up, once, and puts it down on quit. </summary>
    public static class SteamRuntime
    {
        private static bool _attempted;
        private static bool _initialized;
        private static CancellationTokenSource _pump;

        // SubsystemRegistration, not BeforeSceneLoad: the first hook of a Play session, before the workshop
        // installer, so the guard is right before anything asks.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            _initialized = SteamClient.IsValid;
            _attempted = _initialized;

            // A static event outlives the Play session, and the last session's handlers are disposed.
            BeforeShutdown = null;

            // Subscribed HERE and unconditionally, not after Init: `Application.quitting` is a multicast
            // delegate and an earlier handler's exception abandons the rest, so a lazy subscription would run
            // LAST. `-=` first, or each run would stack one.
            Application.quitting -= Shutdown;
            Application.quitting += Shutdown;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif

            // The pump is RESTARTED for a client still valid here: EnsureInitialized exits early and never
            // reaches StartPump. A safety net, not the ordinary path.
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

            // Success is logged too: silence would otherwise mean either "it worked" or "nothing ever asked".
            BHLogger.Log($"Steam client initialized for app {appId}.", null, nameof(SteamRuntime));

            StartPump();
            return true;
        }

        // A UniTask loop, not an ITickable or GameObject: RootScope cannot name a type present in one build
        // of twelve. The token is the session's, cancelled by Shutdown and ResetForSession, so the loop never
        // calls into a shut-down native library.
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

        // It pumps nothing itself (`PumpAsync` does, every frame): pumping here too would drain the same
        // queue twice. What is left is a plain await on the player loop for one Steamworks task, a faulted
        // task throwing as usual.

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

        /// <summary> Raised on the main thread right before the client goes down, while it still
        /// answers: the last moment anything can be written to it. </summary>
        public static event Action BeforeShutdown;

        private static void Shutdown()
        {
            Application.quitting -= Shutdown;
            if (!_initialized) return;

            try
            {
                BeforeShutdown?.Invoke();
            }
            catch (Exception exception)
            {
                // The client must still go down; a handler failing is logged, never a reason to leave it up.
                BHLogger.LogError($"A BeforeShutdown handler threw ({exception})", null, nameof(SteamRuntime));
            }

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