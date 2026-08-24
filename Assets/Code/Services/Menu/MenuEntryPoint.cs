using BH.Core.Utils;
using BH.Services.Menu.Views;
using BH.Services.Shared.Progress;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu
{
    public class MenuEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly Camera _camera;
        private readonly LoadingScreenService _loading;

        public MenuEntryPoint(ViewManager viewManager, Camera camera, LoadingScreenService loading)
        {
            _viewManager = viewManager;
            _camera = camera;
            _loading = loading;
        }

        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _viewManager.Show<StartMenuView>();

            // The menu loads nothing, so it closes the swap's loading screen the moment it is up - the
            // app's own boot goes through here too (`RootEntryPoint.Boot` -> `ScopeManager.Load`).
            _loading.EndScreenLoad();
        }
    }
}