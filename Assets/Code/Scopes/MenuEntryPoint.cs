using Core;
using System;
using System.Threading;
using Core.Services;
using Cysharp.Threading.Tasks;
using UI.Managers;
using VContainer.Unity;

namespace Scopes
{
    public class MenuEntryPoint : IAsyncStartable, IDisposable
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
        
        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await UniTask.WaitUntil(() => _game.RootEnabled, cancellationToken: cancellation);
            _manager.Initialize();
        }
        public void Dispose()
        {
            _manager.Dispose();
        }
    }
}