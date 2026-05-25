using System;
using System.Threading;
using BH.Core.Services;
using BH.Player;
using BH.Services.Game.Views;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.Game
{
    public class GameEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly GameData _gameData;
        
        private readonly PlayerController _playerController;
        private readonly ViewManager _viewManager;
        
        private readonly LevelLoaderService _levelLoader;
        
        public GameEntryPoint(GameData gameData, PlayerController playerController,
            ViewManager viewManager, LevelLoaderService levelLoader)
        {
            _gameData = gameData;
            _playerController = playerController;
            _viewManager = viewManager;
            
            _levelLoader = levelLoader;
        }

        public async UniTask StartAsync(CancellationToken token = new())
        {
            var level = await _levelLoader.LoadLevel(_gameData.MetaInfo.LevelDirectory, token);
            _gameData.SetLevel(level);

            await _playerController.LoadLevel(token);
            _viewManager.Show<GameView>();
        }
        public void Dispose()
        {
            _playerController.UnloadLevel();
            _gameData.ClearLevel();
        }
    }
}