using System.Threading;
using Cysharp.Threading.Tasks;
using VContainer.Unity;

namespace Services.Menu
{
    public class MenuEntryPoint : IAsyncStartable
    {
        private readonly Core.Game _game;
        private readonly MenuManager _manager;

        public MenuEntryPoint(Core.Game game, MenuManager manager)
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