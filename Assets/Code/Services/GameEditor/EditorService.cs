using System.Threading;
using BH.Core.Models;
using BH.Core.Services;
using BH.Services.GameEditor.Views;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using SimpleUITK;
using UnityEngine;

namespace BH.Services.GameEditor
{
    public class EditorService
    {
        private readonly GameData _gameData;
        private readonly LevelLoaderService _levelLoader;
        private readonly ViewManager _manager;

        public EditorService(GameData gameData, LevelLoaderService levelLoader, ViewManager manager)
        {
            _gameData = gameData;
            _levelLoader = levelLoader;
            _manager = manager;
        }
        
        public async UniTask LoadLevelAsync(LevelMetaInfo info, CancellationToken token)
        {
            var level = await _levelLoader.LoadLevel(info.LevelDirectory, token);
            _gameData.SetMeta(info);
            _gameData.SetLevel(level);
            _manager.Hide<EditorSettingsView>();
        }

        public void Save()
        {
            if (_gameData.ValidLevel)
                Debug.Log("Save level");
        }
    }
}