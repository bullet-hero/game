using BH.Services.Menu.Services;
using BH.Services.Menu.Views;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Arena;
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
        [SerializeField] private ArenaSettings _botBackgroundSettings;
        [SerializeField] private MenuSettings _menuSettings;

        // The same asset GameScope and EditorScope point at. GameCycleService is per-scope by
        // convention (see Services.Shared's AGENTS.md), and the menu now needs one for the arena's
        // damage flash - only for the flash: nothing here subscribes to GameDeath.

        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.RegisterInstance(_backgroundSettings);
            builder.RegisterInstance(_botBackgroundSettings);
            builder.RegisterInstance(_menuSettings);

            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<MenuAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // AsSelf ONLY, and that is the switch working: registering the interfaces would let
            // VContainer initialize and tick a background the player did not pick. Which one is live
            // is MenuBackgroundService's answer, re-read every frame - see its header.
            builder.Register<BackgroundShapesService>(Lifetime.Singleton).AsSelf();
            builder.Register<BackgroundBotService>(Lifetime.Singleton).AsSelf();
            builder.Register<MenuBackgroundService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();


            ConfigureUI(builder, layer);

            builder.Register<MenuCameraService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, ViewLayer layer)
        {
            var root = layer.Root;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");

            // Inside StartMenuScreen.uxml, so it appears and goes away with that screen and needs no
            // visibility rule of its own. Unmanaged for the stats overlay's reasons: it belongs to no
            // navigation stack, nothing but its own timer shows it, and Back must never reach it.
            builder.RegisterViewUnmanaged<DeviceToastView>(root, "device-toast");
            builder.RegisterViewUnmanaged<UpdateReadyView>(root, "update-ready");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the four device ones plus the shared gamepad block).

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only.
            builder.RegisterView<LevelsView>(root, "levels-screen");
            builder.RegisterView<AchievementsView>(root, "achievements-screen");
            // Declared inside LevelView.uxml, so they live and die with that screen - only ever
            // opened from there, and LevelView injects them to close them on the way out.
            builder.RegisterView<LevelAuthorsView>(root, "level-authors-view");
            builder.RegisterView<LevelLicensesView>(root, "level-licenses-view");
            builder.RegisterView<LevelView>(root, "level-view");
        }
    }
}
