using System;
using System.Threading;
using BH.GamePlayer;
using BH.GamePlayer.Bots.Warm;
using BH.GamePlayer.Bots.Warm.Models;
using BH.Services.Root.Models;
using BH.Services.Shared;
using BH.Services.Shared.Avatars;
using BH.Shared.Logging;
using Cysharp.Threading.Tasks;
using Unity.Mathematics;

namespace BH.Services.Root.Services.Bots
{
    // Host half of the warm bot: drives the bake a slice per frame under the loading screen, then plays
    // the route back in TARGET mode (Docs/Bots/WARM_BOT.md). A route outlives a restart: Invalidate
    // drops playback bookkeeping only, and WarmBakeKey is re-checked every frame against the live level.

    /// <summary> Bakes a route before the run and follows it. </summary>
    public sealed class WarmBotDriver : IBotDriver, IBotPrebake
    {
        private readonly GameData _gameData;
        private readonly PlayData _playData;
        private readonly PlayerService _playerService;
        private readonly LevelPlayer _player;
        private readonly LevelPlayerSettings _playerSettings;
        private readonly WarmBotSettings _settings;
        private readonly AvatarSettings _avatarSettings;

        private WarmRoute _route;
        private WarmBake _bake;

        // Which waypoint the last dash was pressed at. A route says a dash is spent across a whole
        // SLOT, which is several frames; a press is an edge. This is what turns one into the other,
        // and it is per-playback rather than per-route, so a restart may spend the same dash again.
        private int _dashedIndex = -1;

        // The level frame the debounce above was last answered for. A rewind is the only thing that
        // makes it move backwards, and it is the only thing that can tell one - see ConsumeDash.
        private int _lastFrame = int.MinValue;

        public WarmBotDriver(GameData gameData, PlayData playData, PlayerService playerService,
            LevelPlayer player, LevelPlayerSettings playerSettings, WarmBotSettings settings,
            AvatarSettings avatarSettings)
        {
            _gameData = gameData;
            _playData = playData;
            _playerService = playerService;
            _player = player;
            _playerSettings = playerSettings;
            _settings = settings;
            _avatarSettings = avatarSettings;
        }

        /// <summary> How the last bake ended. </summary>
        public BotPrebakeOutcome Outcome { get; private set; } = BotPrebakeOutcome.None;

        /// <summary> The route being followed, or null. </summary>
        public WarmRoute Route => _route;

        /// <summary> What the last bake did and what it is willing to claim. </summary>
        public WarmBakeReport Report => _route?.Report ?? default;

        // Where the avatar WAS when asked, not where the route said: BotRunTrace reads it from here,
        // because on a warm run ReflexBotDriver is never asked and every trace number came out zero.

        /// <summary> Where the avatar stood the last time this driver was asked for input. </summary>
        public float2 LastAvatarPosition { get; private set; }

        /// <summary> Where the route wanted it to be at that moment. </summary>
        public float2 LastRouteTarget { get; private set; }

        // The route is NOT dropped here, unlike a lookahead: only a change of the level's identity
        // invalidates it, and the key catches that every frame.

        /// <summary> Drops the per-playback bookkeeping. The route survives - see the header. </summary>
        public void Invalidate()
        {
            _dashedIndex = -1;
            _lastFrame = int.MinValue;
        }

        #region Bake

        // Reached only from Services.Game's GameEntryPoint, so the editor preview never bakes.

        public async UniTask PrepareAsync(IBotPrebakeHost host, CancellationToken token)
        {
            _route = null;
            _dashedIndex = -1;
            _lastFrame = int.MinValue;
            Outcome = BotPrebakeOutcome.None;

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized)
            {
                Outcome = BotPrebakeOutcome.Failed;
                return;
            }

            var runtime = _settings.ToRuntime();
            _bake = new WarmBake(_playerSettings, runtime, BuildContext(), _player.Capacities);

            try
            {
                while (_bake.Step(ref _gameData.LevelState, host.FrameBudgetMs))
                {
                    host.ReportProgress(_bake.Progress);
                    await host.YieldFrame(token);
                }

                _route = _bake.Result;
                Outcome = _route == null ? BotPrebakeOutcome.Failed : BotPrebakeOutcome.Ready;

                if (_route != null) LogReport(runtime);
            }
            catch (OperationCanceledException)
            {
                // Abandoning the wait is an answer: with no route TryGetInput declines.
                _route = null;
                Outcome = BotPrebakeOutcome.Cancelled;
            }
            finally
            {
                _bake?.Dispose();
                _bake = null;
                host.ReportProgress(1f);
            }
        }

        private void LogReport(in WarmRuntimeSettings runtime)
        {
            if (!runtime.Diagnostics || _route == null) return;

            // The key carries the seed, so the line shows what the route was baked for; the grid shape
            // rides along because every other number in the line is read against it.
            BHLogger.Log<WarmBotDriver>(
                $"route {_route.Count} waypoints for {_route.Key} " +
                $"| grid {runtime.Resolution.x}x{runtime.Resolution.y} " +
                $"x{runtime.SweepSubSamples} samples | {_route.Report}");
        }

        // Only what this RUN is: clock, length, seed, start. Avatar numbers are AvatarRules constants.

        private WarmBakeContext BuildContext()
            => new(_playerService.Framerate, _playerService.FrameDuration,
                _gameData.LevelState.Settings.Seed, _avatarSettings.DefaultRunData.avatarPosition);

        #endregion

        #region Playback

        // false only with no route at all (cancelled, failed, other level); a frame with no instruction
        // is AvatarInput.None with true, so the player's controls never flicker in.

        public bool TryGetInput(AvatarController controller, out AvatarInput input)
        {
            input = AvatarInput.None;

            if (_route == null || _route.IsEmpty) return false;

            // Re-checked every frame rather than on an event: a stale route is worse than no route,
            // because it plays confidently into a hazard, and no arrangement of subscriptions is as
            // reliable as asking the level what it is.
            if (!_route.Key.Equals(LiveKey()))
            {
                _route = null;
                return false;
            }

            if (!_playerService.IsInitialized || !_gameData.LevelState.Initialized) return true;

            LastAvatarPosition = controller.RunData.avatarPosition;

            var frame = _playData.frameLevel;
            if (!_route.TryGetPosition(frame, out var position)) return true;

            LastRouteTarget = position;
            input = AvatarInput.FromTarget(position, ConsumeDash(controller, frame));
            return true;
        }

        /// <summary> Whether the dash is pressed on this frame - true once per slot the route dashes
        /// across, however many times this frame is asked about. </summary>
        private bool ConsumeDash(AvatarController controller, int frame)
        {
            // A backward playhead clears the debounce: CheckpointService rewinds via SeekFrame, which
            // fires no Invalidate, and a stale _dashedIndex swallows the press on every retry.
            if (frame < _lastFrame) _dashedIndex = -1;
            _lastFrame = frame;

            if (!_route.IsDashing(frame)) return false;

            var index = _route.IndexOfFrame(frame);
            if (index == _dashedIndex) return false;

            // A press is spent only if the avatar can take it: AvatarController.Dash swallows a press
            // that fails CanDash silently. Asking first retries on the next frame, as the verifier does.
            if (!controller.CanDash) return false;

            _dashedIndex = index;
            return true;
        }

        private WarmBakeKey LiveKey()
            => new(_gameData.LevelState.Settings.Seed, _playerService.Framerate,
                _playerService.FrameDuration);

        #endregion

        public void Dispose()
        {
            _bake?.Dispose();
            _bake = null;
            _route = null;
        }
    }
}