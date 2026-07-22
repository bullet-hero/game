using BH.GamePlayer;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu.Services
{
    public class MenuCameraService : IStartable
    {
        private readonly Camera _camera;
        private readonly LevelPlayerSettings _playerSettings;

        public MenuCameraService(Camera camera, LevelPlayerSettings playerSettings)
        {
            _camera = camera;
            _playerSettings = playerSettings;
        }
        
        public void Start()
        {
            _playerSettings.DefaultCameraTransform.ApplyTo(_camera);
            _camera.backgroundColor = Color.black;
        }
    }
}