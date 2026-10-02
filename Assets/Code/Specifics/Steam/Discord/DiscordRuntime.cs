using System;
using System.Threading;
using BH.Services.Shared.Build;
using BH.Services.Shared.Steam.Discord;
using BH.Shared.Logging;
using BH.Specifics.Shared.Steam.Discord;
using Cysharp.Threading.Tasks;
using Discord.Sdk;
using UnityEngine;

namespace BH.Specifics.Steam.Discord
{
    // THE WHOLE DISCORD LIFECYCLE, and it is deliberately the unauthenticated half of the Social SDK:
    // `SetApplicationId` + `UpdateRichPresence`, never `Connect`. That mode talks over RPC to the
    // Discord client running on this PC, needs no OAuth and no account linking, and is all a
    // single-player game has a use for. Nothing here pumps callbacks: the SDK's Unity layer inserts
    // `Discord_RunCallbacks` into the player loop itself.
    //
    // A DISCORD THAT IS NOT RUNNING IS AN ORDINARY STATE, not a fault. The first failed update of a
    // session is logged once and every later one is silent until a success resets that, so a player
    // who starts Discord mid-session simply starts showing up on the next screen change.
    //
    // UPDATES ARE THROTTLED AND COALESCED. Discord accepts five per twenty seconds; only the LATEST
    // pending presence is ever sent (`DiscordUpdateThrottle`), and one equal to the last sent is
    // dropped. A burst of screen changes therefore costs one update, sent when the window opens.
    //
    // THE SAME SESSION DISCIPLINE AS `SteamRuntime`, for the same reason: Enter Play Mode's domain
    // reload is disabled here, so these statics outlive a Play session. `SubsystemRegistration`
    // resets them, and leaving Play mode (Editor) or quitting (player) clears the presence and
    // disposes the client - a presence left behind would keep the Editor "playing Bullet Hero".

    /// <summary> Owns the Discord client and shows the presence it is handed. </summary>
    public static class DiscordRuntime
    {
        private static Client _client;
        private static bool _attempted;
        private static bool _failureLogged;
        private static DiscordUpdateThrottle _throttle;
        private static DiscordActivityText _pending;
        private static DiscordActivityText _lastSent;
        private static bool _hasPending;
        private static bool _hasSent;
        private static CancellationTokenSource _delay;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetForSession()
        {
            Shutdown();

            _attempted = false;
            _failureLogged = false;
            _throttle = new DiscordUpdateThrottle();

            // `-=` first: these statics outlive a Play session, a plain `+=` would stack.
            Application.quitting -= Shutdown;
            Application.quitting += Shutdown;

#if UNITY_EDITOR
            UnityEditor.EditorApplication.playModeStateChanged -= OnPlayModeChanged;
            UnityEditor.EditorApplication.playModeStateChanged += OnPlayModeChanged;
#endif
        }

        /// <summary> Creates the client for <paramref name="applicationId"/> once per session. Never
        /// throws: a missing native library or an unauthored id leaves Discord off. </summary>
        public static void EnsureInitialized(ulong applicationId)
        {
            if (_attempted) return;
            _attempted = true;

            if (applicationId == BuildSpec.NoDiscordAppId)
            {
                BHLogger.LogWarning("This is a Steam build whose BuildSpec carries no DiscordAppId, so Rich " +
                                    "Presence is off. Author it on the spec for this platform.",
                    null, nameof(DiscordRuntime));
                return;
            }

            try
            {
                _client = new Client();
                _client.SetApplicationId(applicationId);
            }
            catch (Exception exception)
            {
                // Caught wide on purpose: a platform whose native library is missing throws
                // DllNotFoundException from the first SDK call, and the game runs on regardless.
                _client = null;
                BHLogger.LogWarning($"Discord SDK did not start ({exception.Message}). Rich Presence is off " +
                                    "for this session.", null, nameof(DiscordRuntime));
                return;
            }

            BHLogger.Log($"Discord Rich Presence ready for application {applicationId}.", null,
                nameof(DiscordRuntime));

            // A presence published before the client existed - RootScope's first screen - goes out now.
            if (_hasPending) Flush();
        }

        /// <summary> Shows <paramref name="text"/> as the presence, or clears it for null - as soon as
        /// Discord's rate limit allows, and only the latest one. </summary>
        public static void Publish(DiscordActivityText text)
        {
            _pending = text;
            _hasPending = true;
            if (_client == null) return;

            Flush();
        }

        private static void Flush()
        {
            if (!_hasPending || _client == null) return;
            if (_hasSent && Equals(_pending, _lastSent))
            {
                _hasPending = false;
                return;
            }

            var now = Time.realtimeSinceStartupAsDouble;
            if (_throttle.TryAcquire(now))
            {
                Send(_pending);
                return;
            }

            if (_delay != null) return;
            _delay = new CancellationTokenSource();
            FlushLaterAsync(_throttle.NextAllowedAt - now, _delay.Token).Forget();
        }

        private static async UniTaskVoid FlushLaterAsync(double seconds, CancellationToken token)
        {
            var cancelled = await UniTask.Delay(TimeSpan.FromSeconds(Math.Max(0.0, seconds)),
                DelayType.Realtime, PlayerLoopTiming.Update, token).SuppressCancellationThrow();
            if (cancelled) return;

            _delay?.Dispose();
            _delay = null;
            Flush();
        }

        private static void Send(DiscordActivityText text)
        {
            _lastSent = text;
            _hasSent = true;
            _hasPending = false;

            if (text == null)
            {
                _client.ClearRichPresence();
                return;
            }

            var activity = new Activity();
            activity.SetType(ActivityTypes.Playing);
            if (text.Details != null) activity.SetDetails(text.Details);
            if (text.State != null) activity.SetState(text.State);

            var assets = new ActivityAssets();
            assets.SetLargeImage(text.LargeImageKey);
            assets.SetLargeText(text.LargeText);
            activity.SetAssets(assets);

            if (text.StartUnixSeconds > 0)
            {
                var timestamps = new ActivityTimestamps();
                timestamps.SetStart((ulong)text.StartUnixSeconds);
                activity.SetTimestamps(timestamps);
            }

            foreach (var entry in text.Buttons)
            {
                var button = new ActivityButton();
                button.SetLabel(entry.Label);
                button.SetUrl(entry.Url);
                activity.AddButton(button);
            }

            _client.UpdateRichPresence(activity, OnUpdated);
        }

        private static void OnUpdated(ClientResult result)
        {
            if (result.Successful())
            {
                _failureLogged = false;
                return;
            }

            // Discord not running is the common case; say it once per streak, not once per screen.
            if (_failureLogged) return;
            _failureLogged = true;
            BHLogger.LogWarning($"Discord did not take the Rich Presence ({result.Error()}). Is the Discord " +
                                "desktop app running?", null, nameof(DiscordRuntime));
        }

#if UNITY_EDITOR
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

            _delay?.Cancel();
            _delay?.Dispose();
            _delay = null;
            _pending = null;
            _lastSent = null;
            _hasPending = false;
            _hasSent = false;

            if (_client == null) return;

            try
            {
                _client.ClearRichPresence();
                _client.Dispose();
            }
            catch (Exception exception)
            {
                BHLogger.LogWarning($"Discord SDK did not shut down cleanly ({exception.Message}).", null,
                    nameof(DiscordRuntime));
            }

            _client = null;
        }
    }
}
