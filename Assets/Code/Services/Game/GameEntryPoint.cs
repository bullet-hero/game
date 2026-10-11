using System;
using System.Threading;
using BH.Core.Services;
using BH.SDK.Models.Enums.Settings;
using BH.SDK.Versions;
using BH.Services.Game.Services;
using BH.Services.Game.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Services.Bots;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
using BH.Services.Shared.ViewsUnmanaged;
using BH.Shared.Logging;
using BH.Shared.Progress;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UniRx;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class GameEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly PlayerService _playerService;
        private readonly GameCycleService _levelService;
        private readonly ViewManager _viewManager;
        private readonly LevelLoaderService _levelLoader;
        private readonly LoadingScreenService _loading;
        private readonly BotService _bots;
        private readonly CheckpointService _checkpoints;
        private readonly ScopeManager _scopes;
        private readonly UpdateRequiredView _updateRequired;
        private readonly LevelProtectionService _protection;

        private readonly CompositeDisposable _disposables = new();

        public GameEntryPoint(GameData gameData, PlayerService playerService,
            GameCycleService levelService, ViewManager viewManager, LevelLoaderService levelLoader,
            LoadingScreenService loading, BotService bots, CheckpointService checkpoints,
            ScopeManager scopes, UpdateRequiredView updateRequired, LevelProtectionService protection)
        {
            _protection = protection;
            _updateRequired = updateRequired;
            _gameData = gameData;
            _playerService = playerService;
            _levelService = levelService;
            _viewManager = viewManager;
            _levelLoader = levelLoader;
            _loading = loading;
            _bots = bots;
            _checkpoints = checkpoints;
            _scopes = scopes;
        }

        public async UniTask StartAsync(CancellationToken token = new())
        {
            _playerService.LevelStarted.Subscribe(_ => _levelService.Start()).AddTo(_disposables);

            // A death is a decision (result window or rewind to a checkpoint), and CheckpointService owns it.
            _levelService.GameDeath.Subscribe(_ => _checkpoints.OnDeath()).AddTo(_disposables);

            // Two linked tokens: the scope's fires when the app or screen is going away; LoadToken fires
            // when the PLAYER pressed Cancel, a request to be elsewhere that only this method can honour.
            using var load = CancellationTokenSource.CreateLinkedTokenSource(token, _scopes.LoadToken);
            var levelToken = load.Token;

            if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel)
            {
                // Editor -> Game round trip: level is already loaded (EditorService skipped
                // DisposeLevel on the way out) - skip the redundant disk reload/registry reload.
                _playerService.ResumeExistingLevel(_gameData.PlayerInfo);
            }
            else
            {
                // Names the failure at the boundary it belongs to: the selection is handed over by
                // GameData across the scope switch, and a menu screen that clears it on the way out
                // used to surface as a NullReferenceException deep inside PathUtils instead.
                _gameData.AssertMeta();

                // THE BACKSTOP, not the gate: the menu already refuses a level that SAYS it is newer.
                // This is the one whose metadata did not say so and whose document still is.
                (bool IsCanceled, (BH.SDK.Models.Level Level, BH.SDK.Serialization.Serializers.SerializationType Format) Result) read;

                // The menu asked for it before the scope switch (LevelsView.LoadLevel) and cached it here.
                var info = _gameData.MetaInfo;
                var passphrase = info.LevelProtected ? _protection.Get(info.Meta.LevelId) : null;
                try
                {
                    read = await _levelLoader.LoadLevel(info, levelToken, passphrase: passphrase)
                        .SuppressCancellationThrow();
                }
                catch (NewerGenerationException e)
                {
                    BHLogger.LogWarning<GameEntryPoint>($"The level is from a newer build ({e.Message})");
                    AbandonLoad();
                    _updateRequired.Open(UpdateRequiredReason.Level);
                    return;
                }

                if (read.IsCanceled) { AbandonLoad(); return; }

                // A level that did not read at all has nothing to play, and SetLevel(null) used to
                // reach InitLevel anyway and fail somewhere far from here.
                if (read.Result.Level == null)
                {
                    // A wrong passphrase was cached unverified: forgotten, the next attempt asks again.
                    if (info.LevelProtected) _protection.Forget(info.Meta.LevelId);

                    BHLogger.LogError<GameEntryPoint>("The level could not be read");
                    AbandonLoad();
                    return;
                }

                _gameData.SetLevel(read.Result.Level);

                // Resources and Building are reported by InitLevel itself, which is the only thing
                // that can see the boundary between them - see PlayerService's header there.
                var built = await _playerService.InitLevel(levelToken).SuppressCancellationThrow();
                if (built) { AbandonLoad(); return; }
            }

            await PrepareBotAsync(levelToken);

            _viewManager.Show<GameView>();

            // After Show, never before: the loading screen is what covers the frames in which this
            // screen's panel exists but every one of its views is still hidden.
            _loading.EndScreenLoad();
        }

        // The only place a bot is given time before a run, here rather than in PlayerService (shared with
        // the editor, which must not pay): "warm bot bakes in normal play only" is a fact of the call graph.
        // Its own stage and its own Cancel; a declined bake leaves the player steering. Docs/Bots/README.md

        private async UniTask PrepareBotAsync(CancellationToken token)
        {
            var kind = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.Bot : BotKind.None;
            if (kind == BotKind.None) return;

            // The level is already running here (both entry paths end in Restart) and a bake yields thousands
            // of frames, so stop first. Stop, not Pause: Pause leaves IsStarted true, so everything asking
            // "is the level being played" would be told yes. The restart puts the playhead back on frame one.
            _playerService.Stop();

            try
            {
                using var cancellation = CancellationTokenSource.CreateLinkedTokenSource(token);
                using (_loading.Begin(LoadingStage.Baking, cancellation.Cancel))
                {
                    var host = new LoadingBotPrebakeHost(_loading);

                    // The linked token is what a Cancel press arrives as. It is NOT rethrown:
                    // abandoning the bake abandons the bake, never the level load around it - the
                    // player asked to start playing sooner, not to go back to the menu.
                    await _bots.PrepareAsync(kind, host, cancellation.Token)
                        .SuppressCancellationThrow();
                }
            }
            finally
            {
                // In a finally because a cancelled bake must leave the level exactly as playable as a
                // finished one - the whole point of cancelling is to start playing.
                _playerService.Restart();
            }
        }

        // Going back, with teardown left to Dispose: the swap unloads this scope like every other exit,
        // and the loading screen is still up in between.
        private void AbandonLoad()
        {
            BHLogger.Log<GameEntryPoint>("Level load abandoned - returning to " + _scopes.BootKey);
            _scopes.Load(_scopes.BootKey);
        }

        public void Dispose()
        {
            if (_gameData.IsEditorRoundTrip)
            {
                _playerService.Stop();
                _playerService.ClearFrame();
            }
            else
            {
                // A LOAD ABANDONED BEFORE THE BUILD never reached `LevelState`, and `RemoveLevel`
                // over a level that was never added is not a no-op. `IsInitialized` is exactly the
                // question "did AddLevel run", since ObserveInitialize is what sets it.
                if (_playerService.IsInitialized) _playerService.DisposeLevel();
                _gameData.ClearLevel();
            }

            _disposables.Dispose();
        }
    }
}