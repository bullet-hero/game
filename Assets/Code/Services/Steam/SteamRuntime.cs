using System;
using System.Threading;
using System.Threading.Tasks;
using BH.Services.Shared.Steam;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Steamworks;
using UnityEngine;

namespace BH.Services.Steam
{
    // THE WHOLE STEAM CLIENT LIFECYCLE, and it is deliberately two calls. Nothing in this build asks
    // Steam anything that is not answered synchronously on the spot, so `Init` and `Shutdown` are
    // the entire contract; the moment the first ASYNCHRONOUS API lands - a workshop query, a
    // download, an achievement - this gains `RunCallbacks` on a tick and `asyncCallbacks` becomes a
    // real decision instead of a default. It is written as one small type so that day changes one
    // file rather than finding a `SteamClient.Init` scattered through a screen.
    //
    // `asyncCallbacks: false` FOR THAT SAME REASON. Facepunch's `true` spawns a dispatcher that
    // pumps callbacks on its own; paying for a pump that nothing subscribes to would be a cost with
    // no reader, and leaving it on would hide the day someone adds an async call and forgets the
    // tick - with it off, that call simply never completes and says so loudly.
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
    // The reset asks `SteamClient` rather than assuming: in the Editor `Application.quitting` fires
    // when the EDITOR quits, not when Play mode ends, so a client brought up in an earlier session
    // is genuinely still up and must not be initialized twice. Still valid means "keep both flags";
    // anything else means "try again, and say so this time".

    /// <summary> Brings the Steam client up, once, and puts it down on quit. </summary>
    public static class SteamRuntime
    {
        private static bool _attempted;
        private static bool _initialized;

        // SubsystemRegistration rather than BeforeSceneLoad: it is the first hook of a Play session
        // and runs before `SteamWorkshopFolder.Install`, so the guard is already correct by the time
        // anything can ask a question. Both hooks run whether or not the domain was reloaded, which
        // is the whole point - with a reload these flags were false anyway and this changes nothing.
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            _initialized = SteamClient.IsValid;
            _attempted = _initialized;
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

            if (appId == SteamWorkshopPath.NoAppId)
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

            // Registered only after a successful Init, so a failed one leaves nothing behind to
            // shut down. Quitting is the only teardown a player build ever performs.
            Application.quitting += Shutdown;
            return true;
        }

        // WHOEVER DECIDED `asyncCallbacks: false` OWES THE PUMP, which is why this lives here and
        // not beside the one query that needs it. Facepunch's `true` spawns a dispatcher of its own
        // and `RunCallbacks` must then NOT be called; the two answers have to come from one place or
        // they drift into either a silent double pump or an await that never completes.
        //
        // IT PUMPS ONLY WHILE SOMETHING IS WAITING, rather than every frame forever. Nothing in this
        // build subscribes to a Steam callback; the only asynchronous call is the workshop query, and
        // it happens when a level browser opens. A permanent per-frame pump would cost every frame of
        // every session to serve that, and it would need a GameObject or a PlayerLoop insertion to
        // exist at all.

        /// <summary> Awaits a Steamworks task, driving Steam's callbacks until it completes.
        /// Cancellation is the caller's token, and a faulted task throws as it normally would. </summary>
        public static async UniTask<T> AwaitPumped<T>(Task<T> task, CancellationToken token)
        {
            while (!task.IsCompleted)
            {
                SteamClient.RunCallbacks();
                await UniTask.Yield(PlayerLoopTiming.Update, token);
            }

            return await task;
        }

        private static void Shutdown()
        {
            Application.quitting -= Shutdown;
            if (!_initialized) return;

            _initialized = false;
            SteamClient.Shutdown();
        }
    }
}