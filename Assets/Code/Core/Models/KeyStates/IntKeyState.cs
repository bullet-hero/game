using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
using BH.SDK.Models.Interfaces.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    public struct IntKeyState : IIntState, IKeyframeState
    {
        [FormerlySerializedAs("Value1")]
        public int value1;
        [FormerlySerializedAs("Value2")]
        public int value2;
        [FormerlySerializedAs("Additional")]
        public int additional;
        [FormerlySerializedAs("Frame")]
        public int frame;
        [FormerlySerializedAs("Time")]
        public float time;
        
        [FormerlySerializedAs("Type")]
        public IntType type;
        [FormerlySerializedAs("Ease")]
        public EaseType ease;
        
        public IntKeyState(LayerKey value, int framerate)
            : this(value.Layer, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public IntKeyState(IntKey value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public IntKeyState(IFloat value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = (IntType)value.GetModelType();

            switch (type)
            {
                case IntType.Value:
                    var floatValue = (FloatValue)value;
                    value1 = (int)floatValue.Value;
                    value2 = 0;
                    additional = 0;
                    break;
                case IntType.RandomMinMax:
                    var floatRandomMinMax = (FloatMinMax)value;
                    value1 = (int)floatRandomMinMax.Min;
                    value2 = (int)floatRandomMinMax.Max;
                    additional = 0;
                    break;
                case IntType.RandomMinMaxStep:
                    var floatRandomMinMaxStep = (FloatMinMaxStep)value;
                    value1 = (int)floatRandomMinMaxStep.Min;
                    value2 = (int)floatRandomMinMaxStep.Max;
                    additional = (int)floatRandomMinMaxStep.Step;
                    break;
                default: throw new ArgumentOutOfRangeException();
            }
        }
        public IntKeyState(IInt value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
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
        
        public IntKeyState(FloatState state, int frame, float time, EaseType ease)
        {
            value1 = (int)state.value1;
            value2 = (int)state.value2;
            additional = (int)state.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = (IntType)state.type;
        }
        public IntKeyState(FloatState state)
        {
            value1 = (int)state.value1;
            value2 = (int)state.value2;
            additional = (int)state.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = (IntType)state.type;
        }
        
        public IntKeyState(IntState state, int frame, float time, EaseType ease)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = state.type;
        }
        public IntKeyState(IntState state)
        {
            value1 = state.value1;
            value2 = state.value2;
            additional = state.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = state.type;
        }
        
        public IntKeyState(int value1, int frame, float time, EaseType ease)
        {
            this.value1 = value1;
            value2 = 0;
            additional = 0;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = IntType.Value;
        }
        public IntKeyState(int value1)
        {
            this.value1 = value1;
            value2 = 0;
            additional = 0;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = IntType.Value;
        }
        
        public IntKeyState(int min, int max, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = 0;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = IntType.RandomMinMax;
        }
        public IntKeyState(int min, int max)
        {
            value1 = min;
            value2 = max;
            additional = 0;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = IntType.RandomMinMax;
        }
        
        public IntKeyState(int min, int max, int step, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = step;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = IntType.RandomMinMaxStep;
        }
        public IntKeyState(int min, int max, int step)
        {
            value1 = min;
            value2 = max;
            additional = step;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = IntType.RandomMinMaxStep;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public IntType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetAdditional() => additional;
    }
}