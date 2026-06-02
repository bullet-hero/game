using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.States;
using BH.SDK.Models.Enum.Values;
using Unity.Mathematics;
using UnityEngine;

namespace BH.Core.Utils
{
    public static class ComponentsMath
    {
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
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