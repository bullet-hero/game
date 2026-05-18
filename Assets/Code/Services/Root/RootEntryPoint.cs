using System;
using System.Threading;
using BHSDK.Models;
using Core.Services;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace Services.Root
{
    public class RootEntryPoint : IAsyncStartable, IDisposable
    {
        private readonly Core.GameData _gameData;
        private readonly FileLoaderService _fileLoader;

        public RootEntryPoint(Core.GameData gameData, FileLoaderService fileLoader)
        {
            _gameData = gameData;
            _fileLoader = fileLoader;
        }

        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await LoadSettings();
            _gameData.RootEnabled = true;
        }
        public void Dispose()
        {
            _gameData.RootEnabled = false;
        }
        
        private async UniTask LoadSettings()
        {
            var settings = await _fileLoader.Load<UserSettings>("settings.json");
            if (settings == null)
            {
                settings = new UserSettings();
                await _fileLoader.Save("settings.json", settings);
            }
            _gameData.Settings = settings;
        }
    }
}