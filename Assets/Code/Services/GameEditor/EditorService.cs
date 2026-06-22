using System;
using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Core.Utils;
using BH.GamePlayer.Models;
using BH.SDK.Models;
using BH.Services.GameEditor.Views;
using BH.Services.GameEditor.ViewsUnmanaged;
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
        private readonly PlayerService _playerService;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, PlayerService playerService)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _playerService = playerService;
        }
        
        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token = new())
        {
            if (_playerService.Data.levelInitialized)
                _playerService.DisposeLevel();
            
            var level = await _levelLoader.LoadLevel(info.LevelDirectory, token);
            
            _gameData.SetMeta(info);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);
            
            await _playerService.InitLevel(token);
        }
        public async UniTask CreateLevelAsync(Level level, LevelMeta meta, CancellationToken token = new())
        {
            if (_playerService.Data.levelInitialized)
                _playerService.DisposeLevel();
            
            var newDirectory = PathUtils.GetLevelDirectoryInfo(meta.LevelGuid);
            var metaInfo = new LevelMetaInfo(newDirectory, meta);
            
            _gameData.SetMeta(metaInfo);
            _gameData.SetPlayerInfo(LevelPlayerInfo.Default);
            _gameData.SetLevel(level);
            
            await _playerService.InitLevel(token);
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