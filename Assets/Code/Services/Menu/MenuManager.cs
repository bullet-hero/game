using System;
using Core.Services;
using Services.Menu.Views;
using SimpleUITK;
using UnityEngine.UIElements;

namespace Services.Menu
{
    public class MenuManager : IDisposable
    {
        private readonly ViewManager _viewManager;
        private readonly FileLoaderService _fileLoader;
        private readonly UIDocument _document;
        private readonly Core.Game _game;

        public MenuManager(FileLoaderService fileLoader,
            UIDocument document, Core.Game game)
        {
            _fileLoader = fileLoader;
            _viewManager = new ViewManager();
            _document = document;
            _game = game;
        }

        public void RegisterViews()
        {
            var root = _document.rootVisualElement;
            _viewManager.RegisterView(new StartMenuView(root.Q("start-menu-screen")));
            _viewManager.RegisterView(new ExitGameView(root.Q("exit-game-screen")));
            _viewManager.RegisterView(new SettingsView(root.Q("settings-screen"), _game, _fileLoader));
            _viewManager.RegisterView(new PlaylistsView(root.Q("playlists-screen")));
            _viewManager.Show<StartMenuView>();
        }
        public void Dispose()
        {
            _viewManager.Dispose();
        }
    }
}