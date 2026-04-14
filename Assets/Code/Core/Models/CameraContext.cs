using BHSDK.Models.Enum;
using Core.Utils;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Models
{
    public struct CameraContext
    {
        public float2 Position;
        public float2 ScreenSize;
        public float Angle;

        public bool IsValid => !ScreenSize.Equals(float2.zero);
        public float Aspect => ScreenSize.x / ScreenSize.y;

        public static readonly CameraContext Default = new(float2.zero, new float2(16, 9), 0f);

        public CameraContext(float2 position, float2 screenSize, float angle)
        {
            Position = position;
            ScreenSize = screenSize;
            Angle = angle;
        }
        public CameraContext(Transform transform)
        {
            var position = transform.position;
            var rotation = transform.rotation;
            var scale = transform.lossyScale;

            Position = new float2(position.x, position.y);
            ScreenSize = new float2(scale.x, scale.y);
            
            Angle = UtilsMath.GetAngleZ(rotation);
        }

        public void SetAngle(Quaternion rotation)
        {
            Angle = UtilsMath.GetAngleZ(rotation);
        }
        
        /*public float2 GetCenter(Alignment anchor)
        {
            return anchor switch
            {
                Alignment.Undefined => float2.zero,
                Alignment.Middle_Center => Position,
                Alignment.Top_Left =>      Position + new float2(-ScreenSize.x,  ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Top_Center =>    Position + new float2(            0,  ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Top_Right =>     Position + new float2( ScreenSize.x,  ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Middle_Left =>   Position + new float2(-ScreenSize.x,             0).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Middle_Right =>  Position + new float2( ScreenSize.x,             0).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Bottom_Left =>   Position + new float2(-ScreenSize.x, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Bottom_Center => Position + new float2(            0, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                Alignment.Bottom_Right =>  Position + new float2( ScreenSize.x, -ScreenSize.y).RotateVectorFast(AngleSin, AngleCos),
                _ => float2.zero
            };
        }*/
        public float2 GetCameraOffset(float2 anchor)
        {
            var lerpScreenOffset = math.lerp(-ScreenSize, ScreenSize, anchor);
            var rotatedScreenSize = lerpScreenOffset.RotateVector(Angle);
            return Position + rotatedScreenSize;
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