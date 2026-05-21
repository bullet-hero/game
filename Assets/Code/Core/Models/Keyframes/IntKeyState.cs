using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.Shared.Utils;
using Core.Models.Interfaces;

namespace Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct IntKeyState : IIntState, IKeyframeState
    {
        // size = 24 bytes, elements size = 22 bytes, padding = 2 bytes
        public const int ByteSize = 24;
        
        public int Value; // 4 bytes
        public int Value2; // 4 bytes
        public int Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public IntType Type; // 1 byte
        public EaseType Ease; // 1 byte
        
        public static readonly float Default = 0f;
        
        public IntKeyState(IntKey value, int framerate)
        {
            Frame = value.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = value.Ease;
            
            Type = value.Value.GetModelType();

            switch (Type)
            {
                case IntType.Value:
                    var intValue = (IntValue)value.Value;
                    Value = intValue.Value;
                    Value2 = 0;
                    Additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value.Value;
                    Value = intRandomMinMax.Min;
                    Value2 = intRandomMinMax.Max;
                    Additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value.Value;
                    Value = intRandomMinMaxStep.Min;
                    Value2 = intRandomMinMaxStep.Max;
                    Additional = intRandomMinMaxStep.Step;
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
        IntType IIntState.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IIntState.GetAdditional() => Additional;
    }
}