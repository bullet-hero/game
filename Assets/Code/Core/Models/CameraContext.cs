using BHSDK.Models.Enum;
using Core.Math;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models
{
    public struct CameraContext
    {
        public float2 Position;
        public float2 ScreenSize;
        public float Angle; // in radians
        
        public float AngleSin;
        public float AngleCos;

        public bool IsValid => !ScreenSize.Equals(float2.zero);
        public float Aspect => ScreenSize.x / ScreenSize.y;

        public static readonly CameraContext Default = new(float2.zero, new float2(16, 9), 0f);

        public CameraContext(float2 position, float2 screenSize, float angle) : this()
        {
            Position = position;
            ScreenSize = screenSize;
            Angle = angle;
            AngleSin = math.sin(Angle);
            AngleCos = math.cos(Angle);
        }
        public CameraContext(Transform transform)
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var scale = transform.lossyScale;

            Position = new float2(position.x, position.y);
            ScreenSize = new float2(scale.x, scale.y);
            
            Angle = UtilsMath.GetAngleZ(rotation);
            AngleSin = math.sin(Angle);
            AngleCos = math.cos(Angle);
        }

        public void SetAngle(Quaternion rotation)
        {
            Angle = UtilsMath.GetAngleZ(rotation);
            AngleSin = math.sin(Angle);
            AngleCos = math.cos(Angle);
        }
        public void SetAngle(float angleDegrees)
        {
            Angle = math.radians(angleDegrees);
            AngleSin = math.sin(Angle);
            AngleCos = math.cos(Angle);
        }
        
        public float2 GetCenter(Anchor anchor)
        {
            return anchor switch
            {
                Anchor.Undefined => float2.zero,
                Anchor.Center_Middle => Position,
                Anchor.Left_Top => Position + new float2(-ScreenSize.x, ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Center_Top => new float2(0, ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Top => new float2(ScreenSize.x, ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Left_Middle => new float2(-ScreenSize.x, 0).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Middle => new float2(ScreenSize.x, 0).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Left_Bottom => new float2(-ScreenSize.x, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Center_Bottom => new float2(0, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Anchor.Right_Bottom => new float2(ScreenSize.x, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                _ => float2.zero
            };
        }

        public void ApplyTo(Camera camera)
        {
            if (!IsValid) return;
            camera.orthographicSize = ScreenSize.y;
            camera.aspect = Aspect;
            camera.transform.localPosition = new Vector3(Position.x, Position.y, 0f);
            camera.transform.localRotation = Quaternion.Euler(0, 0, Angle);
        }
    }
}