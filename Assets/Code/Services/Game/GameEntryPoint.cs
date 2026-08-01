using System;
using System.Threading;
using BH.Core.Services;
using BH.Services.Game.Views;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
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
        
        private readonly CompositeDisposable _disposables = new();
        
        public GameEntryPoint(GameData gameData, PlayerService playerService,
            GameCycleService levelService, ViewManager viewManager, LevelLoaderService levelLoader)
        {
            _gameData = gameData;
            _playerService = playerService;
            _levelService = levelService;
            _viewManager = viewManager;
            _levelLoader = levelLoader;
        }

        public async UniTask StartAsync(CancellationToken token = new())
        {
            _playerService.LevelStarted.Subscribe(_ => _levelService.Start()).AddTo(_disposables);
            _levelService.GameDeath.Subscribe(_ => _playerService.Stop()).AddTo(_disposables);

            // TODO bug Android, crash after first render of player

            if (_gameData.IsEditorRoundTrip && _gameData.ValidLevel)
            {
                // Editor -> Game round trip: level is already loaded (EditorService skipped
                // DisposeLevel on the way out) - skip the redundant disk reload/registry reload.
                _playerService.ResumeExistingLevel(_gameData.PlayerInfo);
            }
            else
            {
                var (level, _) = await _levelLoader.LoadLevel(_gameData.MetaInfo.LevelDirectory, token);
                _gameData.SetLevel(level);

                await _playerService.InitLevel(token);
            }
            _viewManager.Show<GameView>();
        }
        public void Dispose()
        {
            if (_gameData.IsEditorRoundTrip)
            {
                // Stop() still fires LevelStopped -> GameAvatarService.OnLevelStopped() so this
                // session's avatar is cleaned up, but keeps GameData.Level/LevelState loaded for
                // EditorEntryPoint's resume path (see GamePauseView/GameResultView "back to editor").
                // ClearFrame() forces audio/effects/textures/texts to their empty state
                // immediately, since Stop() alone only flips playLevel/playInframe and would
                // otherwise let a frame or two of stale audio/visuals bleed into Editor scope.
                _playerService.Stop();
                _playerService.ClearFrame();
            }
            else
            {
                _playerService.DisposeLevel();
                _gameData.ClearLevel();
            }

            _disposables.Dispose();
        }
    }
}