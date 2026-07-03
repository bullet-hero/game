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
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Float2KeyState : IKeyframeState, IVector2State
    {
        // size = 32 bytes, elements size = 30 bytes, padding = 2 bytes
        public const int ByteSize = 32;
        
        [FormerlySerializedAs("Value1")]
        public float2 value1; // 8 bytes
        [FormerlySerializedAs("Value2")]
        public float2 value2; // 8 bytes
        
        [FormerlySerializedAs("Additional")]
        public float additional; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        [FormerlySerializedAs("Type")]
        public VectorType type; // 1 byte
        
        public Float2KeyState(PosKey value, int framerate)
            : this(value.Pos, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public Float2KeyState(ScaKey value, int framerate)
            : this(value.Scale, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public Float2KeyState(Vector2Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        public Float2KeyState(AlignmentKey value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Float2KeyState(IVector2 value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)value;
                    value1 = vectorValue.ToFloat2();
                    value2 = new float2();
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector2Rect)value;
                    value1 = vectorRandomRect.MinToFloat2();
                    value2 = vectorRandomRect.MaxToFloat2();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector2RectStep)value;
                    value1 = vectorRandomRectStep.MinToFloat2();
                    value2 = vectorRandomRectStep.MaxToFloat2();
                    additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector2Circle)value;
                    value1 = vectorRandomCircle.CenterToFloat2();
                    value2 = new float2();
                    additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Float2KeyState(Vector2State value, int frame, float time, EaseType ease)
        {
            value1 = value.value;
            value2 = value.value2;
            additional = value.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.type;
        }
        public Float2KeyState(Vector2State value)
        {
            value1 = value.value;
            value2 = value.value2;
            additional = value.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = value.type;
        }
        
        public Float2KeyState(float2 value1, int frame, float time, EaseType ease)
        {
            this.value1 = value1;
            value2 = new float2();
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.Value;
        }
        public Float2KeyState(float2 value1)
        {
            this.value1 = value1;
            value2 = new float2();
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.Value;
        }
        
        public Float2KeyState(float2 min, float2 max, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomRect;
        }
        public Float2KeyState(float2 min, float2 max)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomRect;
        }
        
        public Float2KeyState(float2 min, float2 max, float step, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = step;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomRectStep;
        }
        public Float2KeyState(float2 min, float2 max, float step)
        {
            value1 = min;
            value2 = max;
            additional = step;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomRectStep;
        }
        
        public Float2KeyState(float2 center, float radius, int frame, float time, EaseType ease)
        {
            value1 = center;
            value2 = new float2();
            additional = radius;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomCircle;
        }
        public Float2KeyState(float2 center, float radius)
        {
            value1 = center;
            value2 = new float2();
            additional = radius;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomCircle;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => ease;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector2State.GetType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector2State.GetAdditional() => additional;
    }
}