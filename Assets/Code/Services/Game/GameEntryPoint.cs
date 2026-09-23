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

        private readonly CompositeDisposable _disposables = new();

        public GameEntryPoint(GameData gameData, PlayerService playerService,
            GameCycleService levelService, ViewManager viewManager, LevelLoaderService levelLoader,
            LoadingScreenService loading, BotService bots, CheckpointService checkpoints,
            ScopeManager scopes, UpdateRequiredView updateRequired)
        {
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

            // A death used to stop playback here and nothing else could have a say. It is one call
            // further out now because what a lost run does is a decision - the result window, or a
            // rewind to the checkpoint it reached - and CheckpointService is what owns it. Stopping
            // is still what happens on the first of those two branches.
            _levelService.GameDeath.Subscribe(_ => _checkpoints.OnDeath()).AddTo(_disposables);

            // TWO TOKENS, LINKED, AND THEY MEAN DIFFERENT THINGS. VContainer's fires when this scope
            // is destroyed, i.e. the app or the screen is going away and there is nobody left to show
            // anything to. `ScopeManager.LoadToken` fires when the PLAYER pressed Cancel on the
            // loading screen, which is a request to be somewhere else - and the somewhere is decided
            // here, since this is the only thing that knows a level was being opened at all.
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
                try
                {
                    read = await _levelLoader.LoadLevel(_gameData.MetaInfo, levelToken)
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

        // THE ONLY PLACE A BOT IS GIVEN TIME BEFORE A RUN, and it sits here rather than inside
        // PlayerService for one reason: PlayerService is shared with the editor, and the editor must
        // not pay for this. Reaching it from the game screen's own entry point is what makes "the warm
        // bot bakes in normal play only" a fact about the call graph rather than a flag somebody could
        // forget to check - and it covers the Editor -> Game round trip too, which skips InitLevel but
        // is still a run of the level.
        //
        // IT IS ITS OWN STAGE AND ITS OWN CANCEL. A bake is the one stage in this project that knows
        // an honest fraction of itself, and it is long enough that the player must be able to say no -
        // at which point the driver has no route, declines every frame, and they play the level with
        // their own hands. Nothing else has to be told; that is what the bool on IBotDriver is for.

        private async UniTask PrepareBotAsync(CancellationToken token)
        {
            var kind = _gameData.PlayerInfo.Initialized ? _gameData.PlayerInfo.Bot : BotKind.None;
            if (kind == BotKind.None) return;

            // THE LEVEL IS ALREADY RUNNING BY THE TIME WE GET HERE, and that is fine for a load that
            // takes a frame and fatal for one that takes a minute: both InitLevel and
            // ResumeExistingLevel end in Restart, which sets PlayData.playLevel, and PlayerService
            // ticks whether or not a screen is drawn. A bake yields the frame back thousands of times,
            // so without this the player would arrive thirty seconds into their own level.
            //
            // STOP RATHER THAN PAUSE, and the difference is who else can tell. Pause only clears
            // playLevel, so PlayerService.IsStarted stays true and everything that asks "is the level
            // being played" - the avatar service, and the corpus harness waiting for a run to begin -
            // is told yes throughout a bake that has not started anything. Stop says what is actually
            // true: nothing is being played yet.
            //
            // Restarting afterwards rather than merely resuming is what puts the playhead back on
            // frame zero, and it is safe either way: ObserveStart/ObserveStop are guarded by
            // IsStarted, and GameCycleService.Start only re-reads the life count.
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

        // GOING BACK RATHER THAN FORWARD, and the teardown is left to `Dispose`: the swap this
        // starts unloads this scope, which is the same path every other exit from the game screen
        // takes. Nothing is half-shown in between, because the loading screen is still up - the next
        // `BeginScreenLoad` closes this load's session and opens the menu's own.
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