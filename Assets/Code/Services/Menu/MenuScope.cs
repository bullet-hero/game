using BH.Services.Menu.Services;
using BH.Services.Menu.Views;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UnityEngine;
using VContainer;

namespace BH.Services.Menu
{
    public class MenuScope : RootChildLifetimeScope
    {
        [SerializeField] private BackgroundShapesService.Settings _backgroundSettings;
        [SerializeField] private MenuSettings _menuSettings;
        
        protected override void ConfigureChild(IContainerBuilder builder, ScreenPanel panel)
        {
            builder.RegisterInstance(_backgroundSettings);
            builder.RegisterInstance(_menuSettings);

            // The screen this instance answers for: a shortcut outside it is resolved but never
            // dispatched here. The panel root is what its Cancel focus guard reads.
            builder.Register<KeybindingsService>(Lifetime.Singleton)
                .WithParameter(ShortcutContext.Menu)
                .WithParameter(panel.Root)
                .AsImplementedInterfaces().AsSelf();
            builder.Register<BackgroundShapesService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            
            ConfigureUI(builder, panel);

            builder.Register<MenuCameraService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<MenuEntryPoint>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
        }

        private static void ConfigureUI(IContainerBuilder builder, ScreenPanel panel)
        {
            var root = panel.Root;
            builder.RegisterView<StartMenuView>(root, "start-menu-screen");
            builder.RegisterView<ExitGameView>(root, "exit-game-view");
            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the six device ones plus the shared gamepad block).
            builder.RegisterViewUnmanaged<ControlsActiveView>(root, "controls-active-summary");
            builder.RegisterViewUnmanaged<ControlsCommonView>(root, "controls-common");
            builder.RegisterViewUnmanaged<ControlsPriorityView>(root, "controls-priority");
            builder.RegisterViewUnmanaged<ControlsKeyboardMouseView>(root, "controls-keyboard-mouse-group");
            builder.RegisterViewUnmanaged<ControlsTouchscreenView>(root, "controls-touchscreen-group");
            builder.RegisterViewUnmanaged<ControlsGamepadView>(root, "controls-gamepad-group");
            builder.RegisterViewUnmanaged<ControlsDeviceGyroView>(root, "controls-device-gyro-group");
            builder.RegisterViewUnmanaged<ControlsUnsupportedView>(root, "controls-unsupported");
            builder.RegisterViewUnmanaged<ControlsDeviceView>(root, "controls-device-panel");

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only.
            builder.RegisterViewUnmanaged<KeybindingsView>(root, "keybindings-panel");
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