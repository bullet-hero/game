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
using SimpleUITK;
using UnityEngine;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {
        [SerializeField] private GameSettings _gameSettings;

        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.RegisterInstance(_gameSettings).AsSelf();

            builder.Register<GameCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<CheckpointService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            ConfigureUI(builder, layer);
            
            builder.Register<GameEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }

        private static void ConfigureUI(IContainerBuilder builder, ViewLayer layer)
        {
            var root = layer.Root;
            // Unmanaged: GameView adopts it, so it gets an initialize/dispose lifecycle without entering
            // the ViewManager's own show/hide stack - it is an overlay, never a screen.
            builder.RegisterViewUnmanaged<OnScreenControlsView>(root, "onscreen-controls");
            builder.RegisterView<GameView>(root, "game-screen");
            builder.RegisterView<GamePauseView>(root, "game-pause-view");
            builder.RegisterView<GameResultView>(root, "game-result-screen");
            // The Controls tab's panels: each is its own .uxml and its own unmanaged view, adopted by
            // SettingsView (and the device panel adopts the four device ones plus the shared gamepad block).

            // Its rows are built from ShortcutCatalog, so the .uxml carries the containers only.
        }
    }
}