using Services.Menu;
using Services.Menu.Utils;
using Services.Menu.Views;
using Services.Utils;
using SimpleUITK;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace Services
{
    public class MenuScope : LifetimeStartScope
    {
        [SerializeField] private MenuSettings _menuSettings;
        [SerializeField] private Camera _camera;
        [SerializeField] private UIDocument _document;
        [SerializeField] private ViewManagerConfig _viewManagerConfig;
        
        protected override void Configure(IContainerBuilder builder)
        {
            builder.RegisterInstance(_menuSettings).AsSelf();
            builder.RegisterInstance(_camera).AsSelf();
            builder.RegisterInstance(_document).AsSelf();
            builder.RegisterInstance(_viewManagerConfig).AsSelf();

            builder.Register<PlaylistsCache>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PlaylistsExplorer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureViews(builder);

            builder.Register<ViewManager>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private void ConfigureViews(IContainerBuilder builder)
        {
            var root = _document.rootVisualElement;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            builder.RegisterView<SettingsView>(root, "settings-screen");
            builder.RegisterView<PlaylistsView>(root, "playlists-screen");
            builder.RegisterView<LevelView>(root, "level-view");
        }
    }
}