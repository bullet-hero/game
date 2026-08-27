using BH.Services.Menu.Services;
using BH.Services.Menu.Views;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using VContainer;

namespace BH.Services.Menu
{
    public class MenuScope : RootChildLifetimeScope
    {
        [SerializeField] private BackgroundShapesService.Settings _backgroundSettings;
        [SerializeField] private MenuSettings _menuSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.RegisterInstance(_backgroundSettings);
            builder.RegisterInstance(_menuSettings);

            builder.Register<BackgroundShapesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureUI(builder, layer);

            builder.Register<MenuCameraService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, ViewLayer layer)
        {
            var root = layer.Root;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the four device ones plus the shared gamepad block).

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only.
            builder.RegisterView<LevelsView>(root, "levels-screen");
            // Declared inside LevelView.uxml, so they live and die with that screen - only ever
            // opened from there, and LevelView injects them to close them on the way out.
            builder.RegisterView<LevelAuthorsView>(root, "level-authors-view");
            builder.RegisterView<LevelLicensesView>(root, "level-licenses-view");
            builder.RegisterView<LevelView>(root, "level-view");
        }
    }
}