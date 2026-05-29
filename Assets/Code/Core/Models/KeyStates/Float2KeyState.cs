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

namespace BH.Core.Models.KeyStates
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct Float2KeyState : IKeyframeState, IVector2State
    {
        // size = 32 bytes, elements size = 30 bytes, padding = 2 bytes
        public const int ByteSize = 32;
        
        public float2 Value; // 8 bytes
        public float2 Value2; // 8 bytes
        public float Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public VectorType Type; // 1 byte
        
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
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector2Value)value;
                    Value = vectorValue.ToFloat2();
                    Value2 = new float2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector2Rect)value;
                    Value = vectorRandomRect.MinToFloat2();
                    Value2 = vectorRandomRect.MaxToFloat2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector2RectStep)value;
                    Value = vectorRandomRectStep.MinToFloat2();
                    Value2 = vectorRandomRectStep.MaxToFloat2();
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector2Circle)value;
                    Value = vectorRandomCircle.CenterToFloat2();
                    Value2 = new float2();
                    Additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Float2KeyState(Vector2State value, int frame, float time, EaseType ease)
        {
            Value = value.Value;
            Value2 = value.Value2;
            Additional = value.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.Type;
        }
        public Float2KeyState(Vector2State value)
        {
            Value = value.Value;
            Value2 = value.Value2;
            Additional = value.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.Type;
        }
        
        public Float2KeyState(float2 value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = new float2();
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.Value;
        }
        public Float2KeyState(float2 value)
        {
            Value = value;
            Value2 = new float2();
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.Value;
        }
        
        public Float2KeyState(float2 min, float2 max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRect;
        }
        public Float2KeyState(float2 min, float2 max)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRect;
        }
        
        public Float2KeyState(float2 min, float2 max, float step, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRectStep;
        }
        public Float2KeyState(float2 min, float2 max, float step)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRectStep;
        }
        
        public Float2KeyState(float2 center, float radius, int frame, float time, EaseType ease)
        {
            Value = center;
            Value2 = new float2();
            Additional = radius;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomCircle;
        }
        public Float2KeyState(float2 center, float radius)
        {
            Value = center;
            Value2 = new float2();
            Additional = radius;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomCircle;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        VectorType IVector2State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector2State.GetAdditional() => Additional;
    }
}