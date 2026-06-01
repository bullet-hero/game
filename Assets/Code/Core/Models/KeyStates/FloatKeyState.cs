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
        
        public FloatKeyState(LayerKey value, int framerate)
            : this(value.Layer, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public FloatKeyState(ZoomKey value, int framerate)
            : this(value.Zoom, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public FloatKeyState(AngleKey value, int framerate)
            : this(value.Angle, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public FloatKeyState(FloatKey value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public FloatKeyState(IInt value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = (FloatType)value.GetModelType();

            switch (value.GetModelType())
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
        public FloatKeyState(IFloat value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value;
                    Value = floatValue.Value;
                    Value2 = 0f;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    Value = floatRandomMinMax.Min;
                    Value2 = floatRandomMinMax.Max;
                    Additional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    Value = floatRandomMinMaxStep.Min;
                    Value2 = floatRandomMinMaxStep.Max;
                    Additional = floatRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public FloatKeyState(IntState state, int frame, float time, EaseType ease)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = (FloatType)state.Type;
        }
        public FloatKeyState(IntState state)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = (FloatType)state.Type;
        }
        
        public FloatKeyState(FloatState state, int frame, float time, EaseType ease)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = state.Type;
        }
        public FloatKeyState(FloatState state)
        {
            Value = state.Value;
            Value2 = state.Value2;
            Additional = state.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = state.Type;
        }
        
        public FloatKeyState(float value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = 0f;
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = FloatType.Value;
        }
        public FloatKeyState(float value)
        {
            Value = value;
            Value2 = 0f;
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = FloatType.Value;
        }
        
        public FloatKeyState(float min, float max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = FloatType.RandomMinMax;
        }
        public FloatKeyState(float min, float max)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = FloatType.RandomMinMax;
        }
        
        public FloatKeyState(float min, float max, float step, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = FloatType.RandomMinMaxStep;
        }
        public FloatKeyState(float min, float max, float step)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = FloatType.RandomMinMaxStep;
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