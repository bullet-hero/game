using BH.Core.Utils;
using UnityEngine;
using VContainer.Unity;

namespace BH.Services.Menu.Services
{
    public class MenuCameraService : IStartable
    {
        private readonly Camera _camera;

        public MenuCameraService(Camera camera)
        {
            _camera = camera;
        }
        
        public void Start()
        {
            CameraMath.DefaultCameraTransform.ApplyTo(_camera);
            _camera.backgroundColor = Color.black;
        }
    }
}