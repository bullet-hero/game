using System;
using BH.Shared;
using BHSDK.Models.Enum.Values;
using Core.Models;
using Core.Models.Components;
using Unity.Mathematics;

namespace Core.Math
{
    public static class ComponentsMath
    {
        public static float3 GetPos(this PosInstance instance, ref FastNoise noise, ref CameraContext cameraContext, float layerZ)
        {
            var center = cameraContext.GetCenter(instance.Anchor);
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return new float3(center.x + instance.X, center.y + instance.Y, layerZ);
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetPerlinXPlus(instance.Frame, instance.X, instance.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYPlus(instance.Frame, instance.Y, instance.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(instance.X, instance.X2, xt);
                    var yRect = math.lerp(instance.Y, instance.Y2, yt);
                    return new float3(center.x + xRect, center.y + yRect, layerZ);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetPerlinXPlus(instance.Frame, instance.X, instance.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYPlus(instance.Frame, instance.Y, instance.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(instance.X, instance.X2, xt);
                    var yRect = math.lerp(instance.Y, instance.Y2, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.X, instance.X2, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Y, instance.Y2, instance.Additional); // step
                    return new float3(center.x + xRect, center.y + yRect, layerZ);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetPerlinXPlus(instance.Frame, instance.X, instance.Y)) * instance.Additional; // radius
                    var angleRadians = noise.GetPerlinYPlus(instance.Frame, instance.X, instance.Y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.X, instance.Y, angleRadians, distance);
                    return new float3(center.x + circlePoint.x, center.y + circlePoint.y, layerZ);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float GetRot(this RotInstance instance, ref FastNoise noise, ref CameraContext cameraContext)
        {
            switch (instance.Type)
            {
                case FloatType.Value:
                {
                    return instance.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetPerlinZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetPerlinZPlus(instance.Frame, instance.Value, instance.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(instance.Value, instance.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, instance.Value, instance.Value2, instance.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public static float2 GetSca(this ScaInstance instance, ref FastNoise noise, ref CameraContext cameraContext)
        {
            switch (instance.Type)
            {
                case VectorType.Value:
                {
                    return new float2(instance.X, instance.Y);
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetPerlinXMinus(instance.Frame, instance.X, instance.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYMinus(instance.Frame, instance.Y, instance.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(instance.X, instance.X2, xt);
                    var yRect = math.lerp(instance.Y, instance.Y2, yt);
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetPerlinXMinus(instance.Frame, instance.X, instance.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYMinus(instance.Frame, instance.Y, instance.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(instance.X, instance.X2, xt);
                    var yRect = math.lerp(instance.Y, instance.Y2, yt);
                    xRect = UtilsMath.ClampStep(xRect, instance.X, instance.X2, instance.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, instance.Y, instance.Y2, instance.Additional); // step
                    return new float2(xRect, yRect);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetPerlinXMinus(instance.Frame, instance.X, instance.Y)) * instance.Additional; // radius
                    var angleRadians = noise.GetPerlinYMinus(instance.Frame, instance.X, instance.Y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(instance.X, instance.Y, angleRadians, distance);
                    return new float2(circlePoint.x, circlePoint.y);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}