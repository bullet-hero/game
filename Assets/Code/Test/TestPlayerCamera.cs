using System;
using NaughtyAttributes;
using UnityEngine;

namespace Test
{
    public class TestPlayerCamera : MonoBehaviour
    {
        public TestPlayer testPlayer;
        public Camera cam;
        
        [ReadOnly] public Vector2 Position;
        [ReadOnly] public Vector2 ScreenSize;
        [ReadOnly] public float Angle;

        public void Update()
        {
            var cameraContext = testPlayer.LevelPlayer.FrameState.FrameCamera.Value;
            cameraContext.ApplyTo(cam);
            
            Position = cameraContext.Position;
            ScreenSize = cameraContext.ScreenSize;
            Angle = cameraContext.Angle;
        }
    }
}