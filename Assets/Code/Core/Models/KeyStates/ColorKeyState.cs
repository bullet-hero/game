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
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ColorKeyState : IKeyframeState, IColor4State
    {
        // size = 48 bytes, elements size = 46 bytes, padding = 2 bytes
        public const int ByteSize = 48;
        
        public float4 Value; // 16 bytes
        public float4 Value2; // 16 bytes
        public int Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public ColorType Type; // 1 byte
        
        public ColorKeyState(ColorKey value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public ColorKeyState(IColor value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case ColorType.Value:
                    var valueValue = (ColorValue)value;
                    Value = valueValue.ToFloat4();
                    Value2 = new float4();
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)value;
                    Value = new float4();
                    Value2 = new float4();
                    Additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)value;
                    Value = randomMinMax.MinToFloat4();
                    Value2 = randomMinMax.MaxToFloat4();
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public ColorKeyState(Color4State value, int frame, float time, EaseType ease)
        {
            Value = value.value;
            Value2 = value.value;
            Additional = value.additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.type;
        }
        public ColorKeyState(Color4State value)
        {
            Value = value.value;
            Value2 = value.value;
            Additional = value.additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.type;
        }
        
        public ColorKeyState(float4 value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = new float4();
            Additional = 0;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = ColorType.Value;
        }
        public ColorKeyState(float4 value)
        {
            Value = value;
            Value2 = new float4();
            Additional = 0;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = ColorType.Value;
        }
        
        public ColorKeyState(int themeRef, int frame, float time, EaseType ease)
        {
            Value = new float4();
            Value2 = new float4();
            Additional = themeRef;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = ColorType.ThemeRef;
        }
        public ColorKeyState(int themeRef)
        {
            Value = new float4();
            Value2 = new float4();
            Additional = themeRef;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = ColorType.ThemeRef;
        }
        
        public ColorKeyState(float4 min, float4 max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = ColorType.RandomMinMax;
        }
        public ColorKeyState(float4 min, float4 max)
        {
            Value = min;
            Value2 = max;
            Additional = 0;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = ColorType.RandomMinMax;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        ColorType IColor4State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IColor4State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IColor4State.GetAdditional() => Additional;
    }
}