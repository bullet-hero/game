using System;
using BH.Shared;
using BHSDK.Models.Enum.Values;
using Core.Extensions;
using Core.Models;
using Core.Models.Keyframes;
using Core.Models.Values;
using Unity.Mathematics;
using UnityEngine;

namespace Core.Utils
{
    public static class ComponentsMath
    {
        public static float2 GetPos(this PosState state, ref FastNoise noise, AlignmentState pivot, float2 sca)
        {
            var pivotOffset = pivot.GetFloat2(ref noise, state.Frame) * sca;
            return pivotOffset + state.GetFloat2(ref noise, state.Frame);
        }

        public static float2 GetShake(this ShakeState state, ref FastNoise noise, int frame)
        {
            var xt = noise.GetWhiteNoise_XMinus(frame * state.Speed);
            var yt = noise.GetWhiteNoise_YMinus(frame * state.Speed);
            var result = state.Intensity * new float2(xt, yt);
            // Debug.Log($"result: {result}, frame: {frame}");
            return result;
        }
        
        public static float GetZoom(this ZoomState state, ref FastNoise noise)
        {
            switch (state.Value.Type)
            {
                case FloatType.Value:
                {
                    return state.Value.Value;
                }
                case FloatType.RandomMinMax:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    return zRect;
                }
                case FloatType.RandomMinMaxStep:
                {
                    var zt = noise.GetWhiteNoise_ZPlus(state.Frame, state.Value.Value, state.Value.Value2) / 2f + 0.5f;
                    var zRect = math.lerp(state.Value.Value, state.Value.Value2, zt);
                    zRect = UtilsMath.ClampStep(zRect, state.Value.Value, state.Value.Value2, state.Value.Additional); // step
                    return zRect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }

        public static float GetRealAspect() => Screen.width / (float)Screen.height;
        
        public static float GetGameAspect(this ScreenLimitState state)
        {
            switch (state.Type)
            {
                case ScreenLimitType.None:
                {
                    return GetRealAspect();
                }
                case ScreenLimitType.Fixed:
                {
                    return state.Value;
                }
                case ScreenLimitType.Bounds:
                {
                    var aspect = GetRealAspect();
                    aspect = math.clamp(aspect, state.Value, state.Value2);
                    return aspect;
                }
                default: throw new ArgumentOutOfRangeException();
            }
        }
    }
}