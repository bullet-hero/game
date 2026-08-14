using BH.Services.Game.Services;
using BH.Services.Game.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Shared;
using BH.Services.Shared.Utils;
using UnityEngine;
using UnityEngine.UIElements;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {
        [SerializeField] private GameSettings _gameSettings;

        protected override void ConfigureChild(IContainerBuilder builder, UIDocument document)
        {
            builder.RegisterInstance(_gameSettings).AsSelf();

            builder.Register<KeybindingsService>(Lifetime.Singleton).AsImplementedInterfaces().AsSelf();
            builder.Register<GameCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            ConfigureUI(builder, document);
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        private static void ConfigureUI(IContainerBuilder builder, UIDocument document)
        {
            var root = document.rootVisualElement;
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
            builder.RegisterView<SettingsView>(root, "settings-screen");
            builder.RegisterView<ErrorView>(root, "error-screen");
        }
    }
}