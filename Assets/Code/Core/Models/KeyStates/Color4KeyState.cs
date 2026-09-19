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
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    public struct Color4KeyState : IKeyframeState, IColor4State
    {
        [FormerlySerializedAs("Value")]
        public float4 value;
        [FormerlySerializedAs("Value2")]
        public float4 value2;
        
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
        
        public Color4KeyState(Color4Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Color4KeyState(IColor4 value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
            {
                case ColorType.Value:
                    var valueValue = (Color4Value)value;
                    this.value = valueValue.ToFloat4();
                    value2 = new float4();
                    additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (Color4ThemeRef)value;
                    this.value = new float4();
                    value2 = new float4();
                    additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (Color4MinMax)value;
                    this.value = randomMinMax.MinToFloat4();
                    value2 = randomMinMax.MaxToFloat4();
                    additional = 0;
                    break;
                case ColorType.RandomMinMaxUniform:
                    var randomMinMaxUniform = (Color4MinMaxUniform)value;
                    this.value = randomMinMaxUniform.MinToFloat4();
                    value2 = randomMinMaxUniform.MaxToFloat4();
                    additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Color4KeyState(float4 value, float4 value2, int additional,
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

        public static Color4KeyState Get(Color4State value, int frame, float time, EaseType ease) => new()
        {
            type = value.type,
            value = value.value1,
            value2 = value.value2,
            additional = value.additional,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4KeyState Get(Color4State value) => new()
        {
            type = value.type,
            value = value.value1,
            value2 = value.value2,
            additional = value.additional,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color4KeyState GetValue(float4 value, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.Value,
            value = value,
            value2 = new float4(),
            additional = 0,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4KeyState GetValue(float4 value) => new()
        {
            type = ColorType.Value,
            value = value,
            value2 = new float4(),
            additional = 0,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color4KeyState GetThemeRef(int colorThemeRef, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.ThemeRef,
            value = new float4(),
            value2 = new float4(),
            additional = colorThemeRef,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4KeyState GetThemeRef(int colorThemeRef) => new()
        {
            type = ColorType.ThemeRef,
            value = new float4(),
            value2 = new float4(),
            additional = colorThemeRef,
            frame = FrameRules.MinFrame,
            time = FrameRules.MinTime,
            ease = FrameRules.DefaultEase,
        };

        public static Color4KeyState GetMinMax(float4 min, float4 max, int frame, float time, EaseType ease) => new()
        {
            type = ColorType.RandomMinMax,
            value = min,
            value2 = max,
            additional = 0,
            frame = frame,
            time = time,
            ease = ease,
        };
        public static Color4KeyState GetMinMax(float4 min, float4 max) => new()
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
        public float4 GetValue() => value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float4 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditional() => additional;
    }
}