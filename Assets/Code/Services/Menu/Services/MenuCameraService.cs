using BH.Core.Utils;
using BH.Services.Root.Services;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu.Services
{
    public class MenuCameraService : IStartable
    {
        private readonly Camera _camera;
        private readonly CameraColorService _cameraColor;

        public MenuCameraService(Camera camera, CameraColorService cameraColor)
        {
            _camera = camera;
            _cameraColor = cameraColor;
        }
        
        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _cameraColor.SetDefault();
        }
    }
}