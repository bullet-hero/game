using System;
using UnityEngine;

namespace Test
{
    public class TestPlayerCamera : MonoBehaviour
    {
        public TestPlayer testPlayer;
        public Camera cam;

        public void Update()
        {
            var cameraContext = testPlayer.LevelPlayer.Data.CameraContext;
            cameraContext.ApplyTo(cam);
        }
    }
}