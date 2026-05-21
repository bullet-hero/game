using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.Shared.Utils;
using Core.Models.Interfaces;
using Core.Models.Values;

namespace Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FloatKeyState : IFloatState, IKeyframeState
    {
        // size = 24 bytes, elements size = 22 bytes, padding = 2 bytes
        public const int ByteSize = 24;
        
        public float Value; // 4 bytes
        public float Value2; // 4 bytes
        public float Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public FloatType Type; // 1 byte
        public EaseType Ease; // 1 byte
        
        public static readonly float Default = 0f;
        
        public FloatKeyState(FloatKey value, int framerate)
        {
            Frame = value.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = value.Ease;
            
            Type = value.Value.GetModelType();

            switch (Type)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value.Value;
                    Value = floatValue.Value;
                    Value2 = 0f;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value.Value;
                    Value = floatRandomMinMax.Min;
                    Value2 = floatRandomMinMax.Max;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value.Value;
                    Value = floatRandomMinMaxStep.Min;
                    Value2 = floatRandomMinMaxStep.Max;
                    Additional = floatRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => Additional;
    }
}