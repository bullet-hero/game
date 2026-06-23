using BH.GamePlayer;
using BH.Services.Menu.Views;
using BH.Shared.Transforms;
using SimpleUITK;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu
{
    public class MenuEntryPoint : IStartable
    {
        private readonly ViewManager _viewManager;
        private readonly Camera _camera;
        private readonly LevelPlayerSettings _playerSettings;

        public MenuEntryPoint(ViewManager viewManager, Camera camera, LevelPlayerSettings playerSettings)
        {
            _viewManager = viewManager;
            _camera = camera;
            _playerSettings = playerSettings;
        }
        
        public void Start()
        {
            _playerSettings.DefaultCameraTransform.ApplyTo(_camera);
            _viewManager.Show<StartMenuView>();
        }
    }
}