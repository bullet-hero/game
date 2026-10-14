using BH.Services.AvatarHub.Views;
using BH.Services.Root.Services;
using BH.Services.Shared.Progress;
using SimpleUITK;
using VContainer.Unity;

namespace BH.Services.AvatarHub
{
    /// <summary> Opens the Avatar Hub: shows the screen, drops the loading screen. The camera is
    /// AvatarHubCameraService's. </summary>
    public class AvatarHubEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly CameraColorService _cameraColor;
        private readonly LoadingScreenService _loading;

        public AvatarHubEntryPoint(ViewManager viewManager, CameraColorService cameraColor,
            LoadingScreenService loading)
        {
            _viewManager = viewManager;
            _cameraColor = cameraColor;
            _loading = loading;
        }

        public void Start()
        {
            _cameraColor.SetDefault();
            _viewManager.Show<AvatarHubView>();

            // The arena's level loads behind the screen, as in the sandbox.
            _loading.EndScreenLoad();
        }
    }
}
