using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Values;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ClrState : IKeyframeState, IColor4State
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

        public static readonly float4 Default = color.white;

        public ClrState(Clr value, int framerate)
        {
            Frame = value.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Type = value.Value.GetModelType();
            Ease = value.Ease;

            switch (Type)
            {
                case ColorType.Value:
                    var valueValue = (ColorValue)value.Value;
                    Value = valueValue.ToFloat4();
                    Value2 = math.float4(0f);
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)value.Value;
                    Value = math.float4(0f);
                    Value2 = math.float4(0f);
                    Additional = themeRef.ThemeColorIndex;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)value.Value;
                    Value = randomMinMax.MinToFloat4();
                    Value2 = randomMinMax.MaxToFloat4();
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public ClrState(Color4State value, int frame, float time, EaseType ease)
        {
            Value = value.Value;
            Value2 = value.Value;
            Additional = value.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.Type;
        }
        public ClrState(Color4State value)
        {
            Value = value.Value;
            Value2 = value.Value;
            Additional = value.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.Type;
        }
        public ClrState(float4 value)
        {
            Value = value;
            Value2 = new float4();
            Additional = 0;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = ColorType.Value;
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