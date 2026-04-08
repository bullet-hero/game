using System;
using BHSDK.Models.Enum;
using Core.Math;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models
{
    public struct CameraContext : IDisposable
    {
        public float2 Position;
        public float2 BorderScreen; // aka size
        
        public float AngleRadians;
        public float AngleSin;
        public float AngleCos;

        public void SetAngle(float angleDegrees)
        {
            AngleRadians = angleDegrees * Mathf.Deg2Rad;
            AngleSin = math.sin(AngleRadians);
            AngleCos = math.cos(AngleRadians);
        }
        
        public float2 GetCenter(Anchor anchor)
        {
            return anchor switch
            {
                Anchor.Undefined => float2.zero,
                Anchor.Center_Middle => Position,
                Anchor.Left_Top => Position + new float2(-BorderScreen.x, BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Center_Top => new float2(0, BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Top => new float2(BorderScreen.x, BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Left_Middle => new float2(-BorderScreen.x, 0).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Middle => new float2(BorderScreen.x, 0).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Left_Bottom => new float2(-BorderScreen.x, -BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Center_Bottom => new float2(0, -BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Bottom => new float2(BorderScreen.x, -BorderScreen.y).RotateVectorFast(AngleSin, AngleCos),
                _ => float2.zero
            };
        }

        public void Dispose()
        {
            // TODO release managed resources here
        }
    }
}