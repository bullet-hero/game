using System;
using BHSDK.Models;
using Core.Services;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace Services.Root
{
    public class RootEntryPoint : IStartable, IDisposable
    {
        private readonly Core.Game _game;
        private readonly FileLoaderService _fileLoader;

        public RootEntryPoint(Core.Game game, FileLoaderService fileLoader)
        {
            _game = game;
            _fileLoader = fileLoader;
        }

        public async void Start()
        {
            await LoadSettings();
            _game.RootEnabled = true;
        }
        public void Dispose()
        {
            _game.RootEnabled = false;
        }
        
        private async UniTask LoadSettings()
        {
            var settings = await _fileLoader.Load<UserSettings>("settings.json");
            if (settings == null)
            {
                settings = new UserSettings();
                await _fileLoader.Save("settings.json", settings);
            }
            _game.Settings = settings;
        }
    }
}