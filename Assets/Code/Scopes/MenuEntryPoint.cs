using System;
using BHSDK.Models;
using Core;
using Core.Services;
using UI.Managers;
using VContainer.Unity;

namespace Scopes
{
    public class MenuEntryPoint : IStartable, IDisposable
    {
        private readonly Game _game;
        private readonly MenuManager _manager;
        private readonly FileLoaderService _fileLoaderService;

        public MenuEntryPoint(Game game, MenuManager manager,
            FileLoaderService fileLoaderService)
        {
            _game = game;
            _manager = manager;
            _fileLoaderService = fileLoaderService;
        }

        public async void Start()
        {
            var settings = await _fileLoaderService.LoadSettings("settings.json") ?? new UserSettings();
            _game.Settings = settings;
            
            _manager.Initialize();
        }
        public void Dispose()
        {
            _manager.Dispose();
        }
    }
}