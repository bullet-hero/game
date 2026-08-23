using BH.Services.Game.Services;
using BH.Services.Game.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using UnityEngine;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {
        [SerializeField] private GameSettings _gameSettings;

        protected override void ConfigureChild(IContainerBuilder builder, ScreenPanel panel)
        {
            builder.RegisterInstance(_gameSettings).AsSelf();

            // The screen this instance answers for: a shortcut outside it is resolved but never
            // dispatched here. The panel root is what its Cancel focus guard reads.
            builder.Register<KeybindingsService>(Lifetime.Singleton)
                .WithParameter(ShortcutContext.Game)
                .WithParameter(panel.Root)
                .AsImplementedInterfaces().AsSelf();
            builder.Register<GameCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            ConfigureUI(builder, panel);
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        private static void ConfigureUI(IContainerBuilder builder, ScreenPanel panel)
        {
            var root = panel.Root;
            // Unmanaged: GameView adopts it, so it gets an initialize/dispose lifecycle without entering
            // the ViewManager's own show/hide stack - it is an overlay, never a screen.
            builder.RegisterViewUnmanaged<OnScreenControlsView>(root, "onscreen-controls");
            builder.RegisterView<GameView>(root, "game-screen");
            builder.RegisterView<GamePauseView>(root, "game-pause-view");
            builder.RegisterView<GameResultView>(root, "game-result-screen");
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
        }
    }
}