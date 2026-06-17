using BH.Services.Menu.Inframes;
using BH.Services.Menu.Utils;
using BH.Services.Menu.Views;
using BH.Services.Root;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using BH.Services.Shared.Views;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Menu
{
    public class MenuScope : RootChildLifetimeScope
    {
        [SerializeField] private InframeBackgroundShapesService.Settings _backgroundSettings;
        [SerializeField] private MenuSettings _menuSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_backgroundSettings);
            builder.RegisterInstance(_menuSettings);

            builder.Register<InframeBackgroundShapesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            builder.Register<PlaylistsCache>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<PlaylistsExplorer>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureUI(builder, document);

            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, UIDocument document)
        {
            var root = document.rootVisualElement;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            builder.RegisterView<SettingsView>(root, "settings-screen");
            builder.RegisterView<PlaylistsView>(root, "playlists-screen");
            builder.RegisterView<LevelView>(root, "level-view");
        }
    }
}