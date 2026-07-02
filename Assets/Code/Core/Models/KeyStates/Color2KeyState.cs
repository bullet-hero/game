using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Core.Models.KeyStates
{
    public struct Color2KeyState : IKeyframeState, IColor8State
    {
        // size = 96 bytes, elements size = 83 bytes, padding = 13 bytes
        public const int ByteSize = 96;
        
        public float4 ValueA1; // 16 bytes
        public float4 ValueA2; // 16 bytes
        public float4 ValueB1; // 16 bytes
        public float4 ValueB2; // 16 bytes
        public int AdditionalA; // 4 bytes
        public int AdditionalB; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public ColorType TypeA; // 1 byte
        public ColorType TypeB; // 1 byte
        
        public Color2KeyState(Color2Key value, int framerate)
            : this(value.Value1, value.Value2, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Color2KeyState(IColor valueA, IColor valueB, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            
            TypeA = valueA.GetModelType();
            TypeB = valueB.GetModelType();

            switch (TypeA)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)valueA;
                    ValueA1 = colorValue.ToFloat4();
                    ValueA2 = new float4();
                    AdditionalA = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)valueA;
                    ValueA1 = new float4();
                    ValueA2 = new float4();
                    AdditionalA = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)valueA;
                    ValueA1 = randomMinMax.MinToFloat4();
                    ValueA2 = randomMinMax.MaxToFloat4();
                    AdditionalA = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }

            switch (TypeB)
            {
                case ColorType.Value:
                    var colorValue = (ColorValue)valueA;
                    ValueB1 = colorValue.ToFloat4();
                    ValueB2 = new float4();
                    AdditionalB = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)valueA;
                    ValueB1 = new float4();
                    ValueB2 = new float4();
                    AdditionalB = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)valueA;
                    ValueB1 = randomMinMax.MinToFloat4();
                    ValueB2 = randomMinMax.MaxToFloat4();
                    AdditionalB = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public Color2KeyState(float4 valueA1, float4 valueA2, float4 valueB1, float4 valueB2,
            int additionalA, int additionalB, int frame, float time, ColorType typeA, ColorType typeB, EaseType ease)
        {
            ValueA1 = valueA1;
            ValueA2 = valueA2;
            ValueB1 = valueB1;
            ValueB2 = valueB2;
            AdditionalA = additionalA;
            AdditionalB = additionalB;
            Frame = frame;
            Time = time;
            TypeA = typeA;
            TypeB = typeB;
            Ease = ease;
        }

        public static Color2KeyState Get(Color4State value, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = value.value,
            ValueA2 = value.value2,
            ValueB1 = value.value,
            ValueB2 = value.value2,
            AdditionalA = value.additional,
            AdditionalB = value.additional,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = value.type,
            TypeB = value.type,
        };
        public static Color2KeyState Get(Color4State value) => new()
        {
            ValueA1 = value.value,
            ValueA2 = value.value2,
            ValueB1 = value.value,
            ValueB2 = value.value2,
            AdditionalA = value.additional,
            AdditionalB = value.additional,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = value.type,
            TypeB = value.type,
        };
        
        public static Color2KeyState GetDefault(float4 value, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = value,
            ValueA2 = new float4(),
            ValueB1 = value,
            ValueB2 = new float4(),
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.Value,
            TypeB = ColorType.Value,
        };
        public static Color2KeyState GetDefault(float4 value) => new()
        {
            ValueA1 = value,
            ValueA2 = new float4(),
            ValueB1 = value,
            ValueB2 = new float4(),
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.Value,
            TypeB = ColorType.Value,
        };
        
        public static Color2KeyState GetDefault(float4 valueA, float4 valueB, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = valueA,
            ValueA2 = new float4(),
            ValueB1 = valueB,
            ValueB2 = new float4(),
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.Value,
            TypeB = ColorType.Value,
        };
        public static Color2KeyState GetDefault(float4 valueA, float4 valueB) => new()
        {
            ValueA1 = valueA,
            ValueA2 = new float4(),
            ValueB1 = valueB,
            ValueB2 = new float4(),
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.Value,
            TypeB = ColorType.Value,
        };
        
        public static Color2KeyState GetThemeRef(int colorThemeRef, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = new float4(),
            ValueA2 = new float4(),
            ValueB1 = new float4(),
            ValueB2 = new float4(),
            AdditionalA = colorThemeRef,
            AdditionalB = colorThemeRef,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.ThemeRef,
            TypeB = ColorType.ThemeRef,
        };
        public static Color2KeyState GetThemeRef(int colorThemeRef) => new()
        {
            ValueA1 = new float4(),
            ValueA2 = new float4(),
            ValueB1 = new float4(),
            ValueB2 = new float4(),
            AdditionalA = colorThemeRef,
            AdditionalB = colorThemeRef,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.ThemeRef,
            TypeB = ColorType.ThemeRef,
        };
        
        public static Color2KeyState GetThemeRef(int colorAThemeRef, int colorBThemeRef, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = new float4(),
            ValueA2 = new float4(),
            ValueB1 = new float4(),
            ValueB2 = new float4(),
            AdditionalA = colorAThemeRef,
            AdditionalB = colorBThemeRef,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.ThemeRef,
            TypeB = ColorType.ThemeRef,
        };
        public static Color2KeyState GetThemeRef(int colorAThemeRef, int colorBThemeRef) => new()
        {
            ValueA1 = new float4(),
            ValueA2 = new float4(),
            ValueB1 = new float4(),
            ValueB2 = new float4(),
            AdditionalA = colorAThemeRef,
            AdditionalB = colorBThemeRef,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.ThemeRef,
            TypeB = ColorType.ThemeRef,
        };
        
        public static Color2KeyState GetRandomMinMax(float4 min, float4 max, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = min,
            ValueA2 = max,
            ValueB1 = min,
            ValueB2 = max,
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.RandomMinMax,
            TypeB = ColorType.RandomMinMax,
        };
        public static Color2KeyState GetRandomMinMax(float4 min, float4 max) => new()
        {
            ValueA1 = min,
            ValueA2 = max,
            ValueB1 = min,
            ValueB2 = max,
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.RandomMinMax,
            TypeB = ColorType.RandomMinMax,
        };
        
        public static Color2KeyState GetRandomMinMax(float4 minA, float4 maxA, float4 minB, float4 maxB, int frame, float time, EaseType ease) => new()
        {
            ValueA1 = minA,
            ValueA2 = maxA,
            ValueB1 = minB,
            ValueB2 = maxB,
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = frame,
            Time = time,
            Ease = ease,
            TypeA = ColorType.RandomMinMax,
            TypeB = ColorType.RandomMinMax,
        };
        public static Color2KeyState GetRandomMinMax(float4 minA, float4 maxA, float4 minB, float4 maxB) => new()
        {
            ValueA1 = minA,
            ValueA2 = maxA,
            ValueB1 = minB,
            ValueB2 = maxB,
            AdditionalA = 0,
            AdditionalB = 0,
            Frame = FrameRules.MinFrame,
            Time = FrameRules.MinTime,
            Ease = FrameRules.DefaultEase,
            TypeA = ColorType.RandomMinMax,
            TypeB = ColorType.RandomMinMax,
        };
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor8State.GetTypeA() => TypeA;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueA1() => ValueA1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueA2() => ValueA2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor8State.GetAdditionalA() => AdditionalA;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor8State.GetTypeB() => TypeB;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueB1() => ValueB1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor8State.GetValueB2() => ValueB2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor8State.GetAdditionalB() => AdditionalB;
    }
}