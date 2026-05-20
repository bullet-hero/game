using System;
using System.Threading;
using BHSDK.Models;
using Core.Services;
using Core.Utils;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace Services.Root
{
    public class RootEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly Core.GameData _gameData;
        private readonly FileLoaderService _fileLoader;
        private readonly RegistryManager _registryManager;

        public RootEntryPoint(Core.GameData gameData, FileLoaderService fileLoader,
            RegistryManager registryManager)
        {
            _gameData = gameData;
            _fileLoader = fileLoader;
            _registryManager = registryManager;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await LoadSettings();
            _registryManager.BuildGameDefined();
            _gameData.RootEnabled = true;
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
            _gameData.Settings = settings;
        }
    }
}