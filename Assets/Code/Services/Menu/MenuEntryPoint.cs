using BH.Services.Menu.Views;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.Menu
{
    public class MenuEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;

        public MenuEntryPoint(ViewManager viewManager)
        {
            _viewManager = viewManager;
        }
        
        public void Start()
        {
            _viewManager.Show<StartMenuView>();
        }
    }
}