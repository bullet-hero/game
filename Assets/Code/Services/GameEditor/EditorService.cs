using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.GamePlayer.Models;
using BH.Services.GameEditor.Views;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;

namespace BH.Services.GameEditor
{
    public class EditorService : IDisposable
    {
        private readonly GameData _gameData;
        private readonly LevelLoaderService _levelLoader;
        private readonly ViewManager _manager;
        private readonly PlayerService _playerService;

        public EditorService(GameData gameData, LevelLoaderService levelLoader,
            ViewManager manager, PlayerService playerService)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _manager = manager;
            _playerService = playerService;
        }
        
        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token)
        {
            var level = await _levelLoader.LoadLevel(info.LevelDirectory, token);
            _gameData.SetMeta(info);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);
            await _playerService.InitLevel(token);
            _manager.Hide<EditorSettingsView>();
        }
        public void Dispose()
        {
            _playerService.DisposeLevel();
        }

        public void Save()
        {
            if (_gameData.ValidLevel)
                Debug.Log("Save level");
        }

    }
}