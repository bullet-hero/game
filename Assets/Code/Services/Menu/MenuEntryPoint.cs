using System;
using System.Collections.Generic;
using System.Threading;
using Core;
using Cysharp.Threading.Tasks;
using Services.Menu.Views;
using Services.Root;
using SimpleUITK;
using VContainer.Unity;

namespace Services.Menu
{
    public class MenuEntryPoint : IAsyncStartable
    {
        private readonly ViewManager _viewManager;
        private readonly GameData _gameData;

        public MenuEntryPoint(ViewManager viewManager, IReadOnlyList<View> views, GameData gameData)
        {
            _gameData = gameData;
            
            _viewManager = viewManager;
            foreach (var view in views)
                _viewManager.RegisterView(view);
        }
        
        public async UniTask StartAsync(CancellationToken cancellation = new())
        {
            await UniTask.WaitUntil(IsRootEnabled);

            _viewManager.Show<StartMenuView>();
        }

        private bool IsRootEnabled() => _gameData.RootEnabled;
    }
}