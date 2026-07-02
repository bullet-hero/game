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
    public struct Float4KeyState : IKeyframeState, IVector4State
    {
        // size = 48 bytes, elements size = 46 bytes, padding = 2 bytes
        public const int ByteSize = 48;
        
        public float4 Value; // 16 bytes
        public float4 Value2; // 16 bytes
        public float Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public VectorType Type; // 1 byte
        
        public Float4KeyState(Vector4Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Float4KeyState(UVKey value, int framerate)
            : this(value.ToFloat4(), value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Float4KeyState(IVector4 value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector4Value)value;
                    Value = vectorValue.ToFloat4();
                    Value2 = new float4();
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector4Rect)value;
                    Value = vectorRandomRect.MinToFloat4();
                    Value2 = vectorRandomRect.MaxToFloat4();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector4RectStep)value;
                    Value = vectorRandomRectStep.MinToFloat4();
                    Value2 = vectorRandomRectStep.MaxToFloat4();
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector4Circle)value;
                    Value = vectorRandomCircle.CenterToFloat4();
                    Value2 = new float4();
                    Additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Float4KeyState(Vector4State value, int frame, float time, EaseType ease)
        {
            Value = value.value;
            Value2 = value.value2;
            Additional = value.additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.type;
        }
        public Float4KeyState(Vector4State value)
        {
            Value = value.value;
            Value2 = value.value2;
            Additional = value.additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.type;
        }
        
        public Float4KeyState(float4 value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = new float4();
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.Value;
        }
        public Float4KeyState(float4 value)
        {
            Value = value;
            Value2 = new float4();
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.Value;
        }
        
        public Float4KeyState(float4 min, float4 max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRect;
        }
        public Float4KeyState(float4 min, float4 max)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRect;
        }
        
        public Float4KeyState(float4 min, float4 max, float step, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRectStep;
        }
        public Float4KeyState(float4 min, float4 max, float step)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRectStep;
        }
        
        public Float4KeyState(float4 center, float radius, int frame, float time, EaseType ease)
        {
            Value = center;
            Value2 = new float4();
            Additional = radius;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomCircle;
        }
        public Float4KeyState(float4 center, float radius)
        {
            Value = center;
            Value2 = new float4();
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
        VectorType IVector4State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float4 IVector4State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector4State.GetAdditional() => Additional;
    }
}