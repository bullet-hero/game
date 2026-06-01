using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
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
        
        public IntKeyState(LayerKey value, int framerate)
            : this(value.Layer, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public IntKeyState(IntKey value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public IntKeyState(IFloat value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = (IntType)value.GetModelType();

            switch (Type)
            {
                case IntType.Value:
                    var floatValue = (FloatValue)value;
                    Value = (int)floatValue.Value;
                    Value2 = 0;
                    Additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    Value = (int)floatRandomMinMax.Min;
                    Value2 = (int)floatRandomMinMax.Max;
                    Additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    Value = (int)floatRandomMinMaxStep.Min;
                    Value2 = (int)floatRandomMinMaxStep.Max;
                    Additional = (int)floatRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public IntKeyState(IInt value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case IntType.Value:
                    var intValue = (IntValue)value;
                    Value = intValue.Value;
                    Value2 = 0;
                    Additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value;
                    Value = intRandomMinMax.Min;
                    Value2 = intRandomMinMax.Max;
                    Additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value;
                    Value = intRandomMinMaxStep.Min;
                    Value2 = intRandomMinMaxStep.Max;
                    Additional = intRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public IntKeyState(FloatState state, int frame, float time, EaseType ease)
        {
            Value = (int)state.Value;
            Value2 = (int)state.Value2;
            Additional = (int)state.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = (IntType)state.Type;
        }
        public IntKeyState(FloatState state)
        {
            Value = (int)state.Value;
            Value2 = (int)state.Value2;
            Additional = (int)state.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = (IntType)state.Type;
        }
        
        public IntKeyState(IntState state, int frame, float time, EaseType ease)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = state.Type;
        }
        public IntKeyState(IntState state)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = state.Type;
        }
        
        public IntKeyState(int value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = 0;
            Additional = 0;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = IntType.Value;
        }
        public IntKeyState(int value)
        {
            Value = value;
            Value2 = 0;
            Additional = 0;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = IntType.Value;
        }
        
        public IntKeyState(int min, int max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = IntType.RandomMinMax;
        }
        public IntKeyState(int min, int max)
        {
            Value = min;
            Value2 = max;
            Additional = 0;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = IntType.RandomMinMax;
        }
        
        public IntKeyState(int min, int max, int step, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = IntType.RandomMinMaxStep;
        }
        public IntKeyState(int min, int max, int step)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = IntType.RandomMinMaxStep;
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