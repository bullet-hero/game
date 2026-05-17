using System;
using System.Threading.Tasks;
using BHSDK.Models;
using Core;
using Core.Services;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace Scopes
{
    public class RootEntryPoint : IStartable, IDisposable
    {
        private readonly Game _game;
        private readonly FileLoaderService _fileLoader;

        public RootEntryPoint(Game game, FileLoaderService fileLoader)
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
            var settings = await _fileLoader.LoadSettings("settings.json");
            if (settings == null)
            {
                settings = new UserSettings();
                await _fileLoader.SaveSettings("settings.json", settings);
            }
            _game.Settings = settings;
        }
    }
}