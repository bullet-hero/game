using BH.Core.Utils;
using BH.Services.Root.Services;
using BH.Services.Sandbox.Views;
using BH.Services.Shared.Progress;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Sandbox
{
    /// <summary> Opens the sandbox: resets the camera, shows the screen, drops the loading screen. </summary>
    public class SandboxEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly Camera _camera;
        private readonly CameraColorService _cameraColor;
        private readonly LoadingScreenService _loading;

        public SandboxEntryPoint(ViewManager viewManager, Camera camera, CameraColorService cameraColor,
            LoadingScreenService loading)
        {
            _viewManager = viewManager;
            _camera = camera;
            _cameraColor = cameraColor;
            _loading = loading;
        }

        public void Start()
        {
            // A run or the editor may have moved the camera; the arena is laid out against the default.
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _cameraColor.SetDefault();

            _viewManager.Show<SandboxView>();

            // The arena's level loads behind the screen; nothing here waits for it, the same way the
            // menu does not wait for its background.
            _loading.EndScreenLoad();
        }
    }
}
