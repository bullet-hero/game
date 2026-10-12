using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using BH.SDK.Agent;
using BH.SDK.Agent.Messages;
using BH.Services.Shared.Agent;
using BH.Services.Shared.Launch;
using BH.Services.Shared.Progress;
using Cysharp.Threading.Tasks;
using UniRx;

namespace BH.Services.Root.Services
{
    // Why the line is the interface, and the guards: Docs/Architecture/LEVEL_MCP.md,
    // "Navigation and launch".

    /// <summary> Moves the running game to the screen a launch-argument line opens, as a launch with
    /// that line would, minus the restart. </summary>
    public sealed class AppNavigationService
    {
        private readonly LaunchArgsService _launchArgs;
        private readonly ScopeManager _scopes;
        private readonly BusyGateService _busy;
        private readonly List<Action> _guards = new();

        public AppNavigationService(LaunchArgsService launchArgs, ScopeManager scopes, BusyGateService busy)
        {
            _launchArgs = launchArgs;
            _scopes = scopes;
            _busy = busy;
        }

        /// <summary> Adds a check that refuses leaving the current screen by throwing an
        /// <see cref="AgentException"/>; a screen adds it on start and disposes it on end. </summary>
        public IDisposable AddLeaveGuard(Action guard)
        {
            _guards.Add(guard);
            return new Guard(this, guard);
        }

        /// <summary> How many leave guards the screens up now have added. </summary>
        public int GuardCount => _guards.Count;

        /// <summary> Refuses what <see cref="Navigate"/> must not do: a process-wide switch, a swap or a
        /// save in flight, or a screen guard's refusal. </summary>
        public static void Check(LaunchArgs args, bool swapping, bool busy, IEnumerable<Action> guards)
        {
            if (args.Autosave.HasValue || args.SuppressGameSaves || args.FrameStats)
                throw new AgentException(AgentErrorCode.InvalidParams,
                    "--autosave, --suppress-game-saves and --frame-stats apply to a whole launch; " +
                    "pass them to app_launch instead.");

            if (swapping || busy)
                throw new AgentException(AgentErrorCode.Busy,
                    "The game is switching screens or saving; retry in a moment.");

            foreach (var guard in guards) guard();
        }

        // Nothing after Load may touch a screen's object: the outgoing screen is torn down during the wait.

        /// <summary> Parses <paramref name="line"/>, swaps to the screen it opens and arms its requests;
        /// answers once the swap has finished. </summary>
        public async UniTask<AppNavigateResult> Navigate(string line, CancellationToken token)
        {
            var args = LaunchArgsParser.Parse(LaunchArgsParser.Split(line ?? string.Empty));
            Check(args, _scopes.IsSwapping, _busy.IsBusy, _guards.ToArray());

            // Armed as the incoming scope opens, never before: the outgoing screen lives on for the frames
            // the loading screen takes to paint, and a browser in it would take the level and load it there.
            var key = LaunchArgsService.ScopeKeyOf(args) ?? _scopes.BootKey;
            using (_scopes.OnLoad.Take(1).Subscribe(_ => _launchArgs.Request(args)))
            {
                _scopes.Load(key);
                await UniTask.WaitUntil(() => !_scopes.IsSwapping, cancellationToken: token);
            }

            if (_scopes.ActiveKey != key)
                throw new AgentException(AgentErrorCode.Refused, "The author cancelled the screen load.");

            var warnings = args.Diagnostics.ToList();
            if (args.HasLevelTarget && !await WaitForLevelTarget(token))
            {
                _launchArgs.DropPendingLevel();
                warnings.Add($"no level matches '{args.LevelTarget}': give a level id as level_list prints it, " +
                             "or its folder name. Nothing was opened.");
            }

            return new AppNavigateResult
            {
                Screen = key.ToLowerInvariant(),
                Warnings = warnings,
            };
        }

        /// <summary> How long a navigation waits for its level target to be found and opened. </summary>
        public const int LevelTargetWaitSeconds = 30;

        // The target is taken by a browser once its scan finds it, and the open that follows holds the busy
        // slot; both done means the level is up, and the caller's next session.status sees it.
        private async UniTask<bool> WaitForLevelTarget(CancellationToken token)
        {
            var found = UniTask.WaitUntil(() => !_launchArgs.HasPendingLevel && !_busy.IsBusy,
                cancellationToken: token);
            var timeout = UniTask.Delay(TimeSpan.FromSeconds(LevelTargetWaitSeconds), cancellationToken: token);
            await UniTask.WhenAny(found, timeout);
            return !_launchArgs.HasPendingLevel;
        }

        private sealed class Guard : IDisposable
        {
            private AppNavigationService _owner;
            private readonly Action _guard;

            public Guard(AppNavigationService owner, Action guard)
            {
                _owner = owner;
                _guard = guard;
            }

            public void Dispose()
            {
                _owner?._guards.Remove(_guard);
                _owner = null;
            }
        }
    }
}