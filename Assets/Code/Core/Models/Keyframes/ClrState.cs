using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Shared;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using BHSDK.Models.Enum.Values;
using BHSDK.Models.Values;
using Core.Extensions;
using Core.Models.Interfaces;
using Unity.Mathematics;

namespace Core.Models.Keyframes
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

        public ClrState(Clr clr, int framerate)
        {
            Frame = clr.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Type = clr.Color.GetModelType();
            Ease = clr.Ease;

            switch (Type)
            {
                case ColorType.Value:
                    var value = (ColorValue)clr.Color;
                    Value = value.ToFloat4();
                    Value2 = math.float4(0f);
                    Additional = 0;
                    break;
                case ColorType.ThemeRef:
                    var themeRef = (ColorThemeRef)clr.Color;
                    Value = math.float4(0f);
                    Value2 = math.float4(0f);
                    Additional = themeRef.ThemeIndex.Value;
                    break;
                case ColorType.RandomMinMax:
                    var randomMinMax = (ColorMinMax)clr.Color;
                    Value = randomMinMax.MinToFloat4();
                    Value2 = randomMinMax.MaxToFloat4();
                    Additional = 0;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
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
        float IColor4State.GetAdditional() => Additional;
    }
}