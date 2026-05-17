using System.Threading;
using Core;
using Cysharp.Threading.Tasks;
using UnityEngine;
using VContainer.Unity;

namespace Content.Scopes
{
    public class MenuEntryPoint : IAsyncStartable
    {
        private readonly Game _game;
        private readonly MenuManager _manager;

        public MenuEntryPoint(Game game, MenuManager manager)
        {
            _game = game;
            _manager = manager;
        }
        
        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await UniTask.WaitUntil(IsRootEnabled);
            _manager.RegisterViews();
        }

        private bool IsRootEnabled()
        {
            return _game.RootEnabled;
        }
    }
}