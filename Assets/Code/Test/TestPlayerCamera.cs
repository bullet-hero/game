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
            var cameraContext = testPlayer.LevelPlayer.FrameData.CameraContext;
            cameraContext.ApplyTo(cam);
        }
    }
}