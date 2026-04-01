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
        public static float3 GetPos(this PosInstance pos, ref FastNoise noise, ref CameraContext cameraContext, float layerZ)
        {
            var center = cameraContext.GetCenter(pos.Anchor);
            switch (pos.Type)
            {
                case VectorType.Value:
                {
                    return new float3(center.x + pos.X, center.y + pos.Y, layerZ);
                }
                case VectorType.RandomRect:
                {
                    var xt = noise.GetPerlinXPlus(pos.Frame, pos.X, pos.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYPlus(pos.Frame, pos.Y, pos.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(pos.X, pos.X2, xt);
                    var yRect = math.lerp(pos.Y, pos.Y2, yt);
                    return new float3(center.x + xRect, center.y + yRect, layerZ);
                }
                case VectorType.RandomRectStep:
                {
                    var xt = noise.GetPerlinXPlus(pos.Frame, pos.X, pos.X2) / 2f + 0.5f;
                    var yt = noise.GetPerlinYPlus(pos.Frame, pos.Y, pos.Y2) / 2f + 0.5f;
                    var xRect = math.lerp(pos.X, pos.X2, xt);
                    var yRect = math.lerp(pos.Y, pos.Y2, yt);
                    xRect = UtilsMath.ClampStep(xRect, pos.X, pos.X2, pos.Additional); // step
                    yRect = UtilsMath.ClampStep(yRect, pos.Y, pos.Y2, pos.Additional); // step
                    return new float3(center.x + xRect, center.y + yRect, layerZ);
                }
                case VectorType.RandomCircle:
                {
                    // https://www.youtube.com/watch?v=4y_nmpv-9lI
                    // Use distribution through Sqrt, because it uses one number.
                    // Not optimal, but random predicted
                    var distance = math.sqrt(noise.GetPerlinYPlus(pos.Frame, pos.X, pos.Y)) * pos.Additional; // radius
                    var angleRadians = noise.GetPerlinYMinus(pos.Frame, pos.X, pos.Y) * math.PI; // -PI - PI
                    
                    var circlePoint = UtilsMath.PointInCircle(pos.X, pos.Y, angleRadians, distance);
                    return new float3(center.x + circlePoint.x, center.y + circlePoint.y, layerZ);
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}