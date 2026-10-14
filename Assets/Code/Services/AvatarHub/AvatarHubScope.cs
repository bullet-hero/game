using BH.Services.AvatarHub.Services;
using BH.Services.AvatarHub.Views;
using BH.Services.Root.Utils;
using BH.Services.Shared;
using BH.Services.Shared.Controls;
using BH.Services.Shared.Utils;
using SimpleUITK;
using VContainer;

namespace BH.Services.AvatarHub
{
    // Its own screen so the skin is judged on the live avatar, framed close, with nothing of the menu
    // around it. An empty arena: no hazards, nothing here is a run.

    /// <summary> The Avatar Hub's composition root: choosing and editing the worn skin. </summary>
    public class AvatarHubScope : RootChildLifetimeScope
    {
        protected override void ConfigureChild(IContainerBuilder builder, ViewLayer layer)
        {
            builder.Register<GameCycleService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<AvatarHubAvatarService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<AvatarHubArenaService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
            builder.Register<AvatarHubCameraService>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();

            var root = layer.Root;
            // Unmanaged and adopted by AvatarHubView, as SandboxView adopts it.
            builder.RegisterViewUnmanaged<OnScreenControlsView>(root, "onscreen-controls");
            builder.RegisterView<AvatarHubView>(root, "avatar-hub-screen");
            builder.RegisterView<AvatarSkinsModalView>(root, "avatar-skins-modal");
            builder.RegisterView<AvatarMeshEditorView>(root, "avatar-mesh-editor");

            builder.Register<AvatarHubEntryPoint>(Lifetime.Singleton).AsSelf().AsImplementedInterfaces();
        }
    }
}
