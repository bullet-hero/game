using BH.Services.Game.Services;
using BH.Services.Game.Views;
using BH.Services.Root.Services;
using BH.Core.Models;
using BH.Services.Root.Utils;
using BH.Services.Root.Views;
using BH.Services.Root.Views.Controls;
using BH.Services.Root.Views.Keybindings;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Keybindings;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using VContainer;

namespace BH.Services.Game
{
    public class GameScope : RootChildLifetimeScope
    {

        // The level being played decides which way the phone is held, falling back to the player's
        // own setting where the level stated no preference. The pause menu and the result window are
        // drawn inside this scope and therefore keep the level's orientation, which is right:
        // rotating the phone because a modal opened would be worse than any layout problem it has.
        protected override OrientationContext OrientationContext => OrientationContext.Level;

        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {

            builder.Register<GameCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCollidersOnlyService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<GameService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
            builder.Register<GameAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<CheckpointService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            // Registered HERE and nowhere else, which is what keeps the menu background arena out of
            // the statistics: that arena drives a real avatar through the same code, but it lives in
            // MenuScope and this collector does not exist there.
            builder.Register<GameStatisticsService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            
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