using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Values;
using UnityEngine.Serialization;

namespace BH.Core.Models.States
{
    [Serializable]
    public struct ScreenLimitState : IScreenLimitState
    {
        [FormerlySerializedAs("Value1")]
        public float value1;
        [FormerlySerializedAs("Value2")]
        public float value2;
        [FormerlySerializedAs("Type")]
        public ScreenLimitType type;
        
        public bool HasLimit => type != ScreenLimitType.None;

        public ScreenLimitState(IScreenLimit screenLimit)
        {
            type = screenLimit.GetModelType();

            switch (type)
            {
                case ScreenLimitType.None:
                    value1 = 0f;
                    value2 = 0f;
                    break;
                case ScreenLimitType.Fixed:
                    var fixedLimit = (ScreenLimitFixed)screenLimit;
                    value1 = fixedLimit.Aspect.GetAspect();
                    value2 = 0f;
                    break;
                case ScreenLimitType.Bounds:
                    var boundLimit = (ScreenLimitBounds)screenLimit;
                    value1 = boundLimit.MinAspect.GetAspect();
                    value2 = boundLimit.MaxAspect.GetAspect();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ScreenLimitType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetValue1() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetValue2() => value2;
    }
}