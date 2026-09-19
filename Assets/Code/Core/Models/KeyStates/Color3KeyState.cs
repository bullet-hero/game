using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    // alpha is not stored: this state is implicitly fully opaque (alpha = 1)
    [Serializable]
    public struct Color3KeyState : IKeyframeState, IColor3State
    {
        [FormerlySerializedAs("Value")]
        public float3 value;
        [FormerlySerializedAs("Value2")]
        public float3 value2;

        [FormerlySerializedAs("Additional")]
        public int additional;
        [FormerlySerializedAs("Frame")]
        public int frame;
        [FormerlySerializedAs("Time")]
        public float time;

        [FormerlySerializedAs("Ease")]
        public EaseType ease;
        [FormerlySerializedAs("Type")]
        public ColorType type;
        
        public Color3KeyState(Color3Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }

        public Color3KeyState(IColor3 value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
            {
                case ColorType.Value:
                    var valueValue = (Color3Value)value;
                    this.value = valueValue.ToFloat3();
                    value2 = new float3();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (Color3ThemeRef)value;
                    this.value = new float3();
                    value2 = new float3();
                    additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (Color3MinMax)value;
                    this.value = randomMinMax.MinToFloat3();
                    value2 = randomMinMax.MaxToFloat3();
                    additional = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var randomMinMaxUniform = (Color3MinMaxUniform)value;
                    this.value = randomMinMaxUniform.MinToFloat3();
                    value2 = randomMinMaxUniform.MaxToFloat3();
                    additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        public Color3KeyState(float3 value, float3 value2, int additional,
            int frame, float time, EaseType ease, ColorType type)
        {
            this.value = value;
            this.value2 = value2;
            this.additional = additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            this.type = type;
        }

        public static Color3KeyState Get(Color3State value, int frame, float time, EaseType ease) => new()
        {
            type = value.type,
            value = value.value1,
            value2 = value.value2,
            additional = value.additional,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color3KeyState Get(Color3State value) => new()
        {
            type = value.type,
            value = value.value1,
            value2 = value.value2,
            additional = value.additional,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color3KeyState GetValue(float3 value, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.Value,
            value = value,
            value2 = new float3(),
            additional = 0,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color3KeyState GetValue(float3 value) => new()
        {
            type = ColorType.Value,
            value = value,
            value2 = new float3(),
            additional = 0,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color3KeyState GetThemeRef(int colorThemeRef, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.ThemeRef,
            value = new float3(),
            value2 = new float3(),
            additional = colorThemeRef,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color3KeyState GetThemeRef(int colorThemeRef) => new()
        {
            type = ColorType.ThemeRef,
            value = new float3(),
            value2 = new float3(),
            additional = colorThemeRef,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color3KeyState GetMinMax(float3 min, float3 max, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.RandomMinMax,
            value = min,
            value2 = max,
            additional = 0,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color3KeyState GetMinMax(float3 min, float3 max) => new()
        {
            type = ColorType.RandomMinMax,
            value = min,
            value2 = max,
            additional = 0,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;


        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ColorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditional() => additional;
    }
}
