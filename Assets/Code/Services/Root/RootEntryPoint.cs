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
        private readonly FileLoaderService _fileLoader;
        private readonly RegistryManager _registryManager;

        public RootEntryPoint(GameData gameData, ScopeManager scopeManager,
            FileLoaderService fileLoader, RegistryManager registryManager)
        {
            _gameData = gameData;
            _scopeManager = scopeManager;
            _fileLoader = fileLoader;
            _registryManager = registryManager;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await LoadSettings();
            _registryManager.BuildGameDefined();
            _gameData.RootEnabled = true;
            
            _scopeManager.Boot();
        }
        public void Dispose()
        {
            _gameData.RootEnabled = false;
        }
        
        private async UniTask LoadSettings()
        {
            var settings = await _fileLoader.Load<UserSettings>(BasePathType.PersistentData, FileNames.SettingsFileName);
            if (settings == null)
            {
                settings = new UserSettings();
                await _fileLoader.Save(BasePathType.PersistentData, FileNames.SettingsFileName, settings);
            }
            _gameData.SetSettings(settings);
        }
    }
}