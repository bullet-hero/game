using BH.Core.Utils;
using BH.Services.Menu.Views;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu
{
    public class MenuEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly Camera _camera;

        public MenuEntryPoint(ViewManager viewManager, Camera camera)
        {
            _viewManager = viewManager;
            _camera = camera;
        }
        
        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _viewManager.Show<StartMenuView>();
        }
    }
}