using BH.Services.Root.Utils;
using BH.Services.Sandbox.Services;
using BH.Services.Sandbox.Views;
using BH.Services.Shared;
using BH.Services.Shared.Arena;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Utils;
using SimpleUITK;
using UnityEngine;
using VContainer;

namespace BH.Services.Sandbox
{
    // THE SANDBOX IS ITS OWN SCREEN rather than a mode of Game or Menu: an arena the player drives,
    // with a panel that fires attacks, changes the control mode live and runs the tutorial. It shares
    // the arena with the menu's background (Services.Shared's Arena/) and nothing with Game - no
    // checkpoints, no result screen, no statistics, because nothing here is a run.

    /// <summary> The sandbox screen's composition root. </summary>
    public class SandboxScope : RootChildLifetimeScope
    {
        [SerializeField] private ArenaSettings _arenaSettings = new();

        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.RegisterInstance(_arenaSettings);

            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<SandboxAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<SandboxArenaService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<SandboxTutorialService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<SandboxCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            var root = layer.Root;
            // Unmanaged and adopted by SandboxView, exactly as GameView adopts it in a run.
            builder.RegisterViewUnmanaged<OnScreenControlsView>(root, "onscreen-controls");
            builder.RegisterView<SandboxView>(root, "sandbox-screen");

            builder.Register<SandboxEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}
