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
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FloatKeyState : IFloatState, IKeyframeState
    {
        // size = 24 bytes, elements size = 22 bytes, padding = 2 bytes
        public const int ByteSize = 24;
        
        [FormerlySerializedAs("Value1")]
        public float value1; // 4 bytes
        [FormerlySerializedAs("Value2")]
        public float value2; // 4 bytes
        [FormerlySerializedAs("Additional")]
        public float additional; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        
        [FormerlySerializedAs("Type")]
        public FloatType type; // 1 byte
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        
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
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = (FloatType)value.GetModelType();

            switch (value.GetModelType())
            {
                case IntType.Value:
                    var intValue = (IntValue)value;
                    value1 = intValue.Value;
                    value2 = 0;
                    additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var intRandomMinMax = (IntMinMax)value;
                    value1 = intRandomMinMax.Min;
                    value2 = intRandomMinMax.Max;
                    additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var intRandomMinMaxStep = (IntMinMaxStep)value;
                    value1 = intRandomMinMaxStep.Min;
                    value2 = intRandomMinMaxStep.Max;
                    additional = intRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public FloatKeyState(IFloat value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
            {
                case FloatType.Value:
                    var floatValue = (FloatValue)value;
                    value1 = floatValue.Value;
                    value2 = 0f;
                    additional = 0f;
                    break;
                case FloatType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    value1 = floatRandomMinMax.Min;
                    value2 = floatRandomMinMax.Max;
                    additional = 0f;
                    break;
                case FloatType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    value1 = floatRandomMinMaxStep.Min;
                    value2 = floatRandomMinMaxStep.Max;
                    additional = floatRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        
        public FloatKeyState(IntState state, int frame, float time, EaseType ease)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = (FloatType)state.type;
        }
        public FloatKeyState(IntState state)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = (FloatType)state.type;
        }
        
        public FloatKeyState(FloatState state, int frame, float time, EaseType ease)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = state.type;
        }
        public FloatKeyState(FloatState state)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = state.type;
        }
        
        public FloatKeyState(float value1, int frame, float time, EaseType ease)
        {
            this.value1 = value1;
            value2 = 0f;
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = FloatType.Value;
        }
        public FloatKeyState(float value1)
        {
            this.value1 = value1;
            value2 = 0f;
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = FloatType.Value;
        }
        
        public FloatKeyState(float min, float max, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = FloatType.RandomMinMax;
        }
        public FloatKeyState(float min, float max)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = FloatType.RandomMinMax;
        }
        
        public FloatKeyState(float min, float max, float step, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = step;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = FloatType.RandomMinMaxStep;
        }
        public FloatKeyState(float min, float max, float step)
        {
            value1 = min;
            value2 = max;
            additional = step;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = FloatType.RandomMinMaxStep;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => additional;
    }
}