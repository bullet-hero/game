using Core;
using UI.Base;
using UI.Views;
using UnityEngine.UIElements;

namespace UI.Managers
{
    public class MenuManager : UIManager
    {
        private readonly UIDocument _document;
        private readonly Game _game;

        public MenuManager(UIDocument document, Game game)
        {
            _document = document;
            _game = game;
        }

        protected override void RegisterViews()
        {
            var root = _document.rootVisualElement;
            Register(new StartMenuView(root.Q("start-menu-screen"), this), true);
            Register(new ExitGameView(root.Q("exit-game-screen"), this));
            Register(new SettingsView(root.Q("settings-screen"), this, _game));
        }
    }
}