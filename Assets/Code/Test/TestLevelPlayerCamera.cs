using System;
using NaughtyAttributes;
using UnityEngine;

namespace Test
{
    public class TestLevelPlayerCamera : MonoBehaviour
    {
        public TestLevelPlayer _testLevelPlayer;
        public Camera cam;
        
        [ReadOnly] public Vector2 Position;
        [ReadOnly] public Vector2 ScreenSize;
        [ReadOnly] public float Angle;

        public void Update()
        {
            var cameraContext = _testLevelPlayer.LevelPlayer.FrameState.FrameCamera.Value;
            cameraContext.ApplyTo(cam);
            
            Position = cameraContext.Position;
            ScreenSize = cameraContext.ScreenSize;
            Angle = cameraContext.Angle;
        }
    }
}