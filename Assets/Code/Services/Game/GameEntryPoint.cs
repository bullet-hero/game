using System;
using System.Threading;
using BH.Core.Services;
using BH.Services.Game.Views;
using BH.Services.Root;
using BH.Services.Root.Services;
using BH.Services.Shared;
using BH.Services.Shared.Progress;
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

        private readonly CompositeDisposable _disposables = new();

        public GameEntryPoint(GameData gameData, PlayerService playerService,
            GameCycleService levelService, ViewManager viewManager, LevelLoaderService levelLoader,
            LoadingScreenService loading)
        {
            _gameData = gameData;
            _playerService = playerService;
            _levelService = levelService;
            _viewManager = viewManager;
            _levelLoader = levelLoader;
            _loading = loading;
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

                // Two stages rather than one, because the two halves fail differently for whoever is
                // watching: waiting on a level's own images and audio is not the same wait as the
                // main-thread `LevelState` build, and the spinner stops moving only during the second.
                _loading.Report(LoadingStage.Resources);
                await _playerService.InitLevel(token);
                _loading.Report(LoadingStage.Building);
            }

            _viewManager.Show<GameView>();

            // After Show, never before: the loading screen is what covers the frames in which this
            // screen's panel exists but every one of its views is still hidden.
            _loading.EndScreenLoad();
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
                _playerService.DisposeLevel();
                _gameData.ClearLevel();
            }

            _disposables.Dispose();
        }
    }
}