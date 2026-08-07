using BH.Services.Menu.Services;
using BH.Services.Menu.Views;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Menu
{
    public class MenuScope : RootChildLifetimeScope
    {
        [SerializeField] private BackgroundShapesService.Settings _backgroundSettings;
        [SerializeField] private MenuSettings _menuSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_backgroundSettings);
            builder.RegisterInstance(_menuSettings);

            builder.Register<KeybindingsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<BackgroundShapesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureUI(builder, document);

            builder.Register<MenuCameraService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, UIDocument document)
        {
            var root = document.rootVisualElement;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            builder.RegisterView<SettingsView>(root, "settings-screen");
            builder.RegisterView<ErrorView>(root, "error-screen");
            builder.RegisterView<LevelsView>(root, "levels-screen");
            // Declared inside LevelView.uxml, so they live and die with that screen - only ever
            // opened from there, and LevelView injects them to close them on the way out.
            builder.RegisterView<LevelAuthorsView>(root, "level-authors-view");
            builder.RegisterView<LevelLicensesView>(root, "level-licenses-view");
            builder.RegisterView<LevelView>(root, "level-view");
        }
    }
}