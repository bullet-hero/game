using System;
using System.Threading;
using BH.Core.Services;
using BH.Core.Utils;
using BH.SDK.Models;
using BH.Services.Root.Services;
using BH.Services.Shared;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace BH.Services.Root
{
    public class RootEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly GameData _gameData;
        private readonly ScopeManager _scopeManager;
        private readonly PlayerService _playerService;
        private readonly FileLoaderService _fileLoader;

        public RootEntryPoint(GameData gameData, ScopeManager scopeManager,
            PlayerService playerService, FileLoaderService fileLoader)
        {
            _gameData = gameData;
            _scopeManager = scopeManager;
            _playerService = playerService;
            _fileLoader = fileLoader;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await LoadSettings();
            await _playerService.InitGame(cancellation);
            _gameData.RootEnabled = true;
            _scopeManager.Boot();
        }
        public void Dispose()
        {
            _gameData.RootEnabled = false;
            _playerService.DisposeGame();
        }
        
        private async UniTask LoadSettings()
        {
            var settings = await _fileLoader.Load<UserSettings>(BasePathType.PersistentData, FileNames.SettingsFileName);
            if (settings == null)
            {
                settings = new UserSettings();
                await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, settings);
            }
            _gameData.PullSettings(settings);
        }
    }
}