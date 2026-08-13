using BH.Services.Game.Services;
using BH.Services.Game.Views;
using BH.Services.Root.Services;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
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
            // TODO temporary, see TouchControlsView. Both are unmanaged: GameView adopts
            // TouchControlsView, which in turn adopts TouchJoystickView, so each gets an
            // initialize/dispose lifecycle without entering the ViewManager's show/hide stack.
            builder.RegisterViewUnmanaged<TouchJoystickView>(root, "touch-joystick");
            builder.RegisterViewUnmanaged<TouchControlsView>(root, "touch-controls");
            builder.RegisterView<GameView>(root, "game-screen");
            builder.RegisterView<GamePauseView>(root, "game-pause-view");
            builder.RegisterView<GameResultView>(root, "game-result-screen");
            builder.RegisterView<SettingsView>(root, "settings-screen");
            builder.RegisterView<ErrorView>(root, "error-screen");
        }
    }
}