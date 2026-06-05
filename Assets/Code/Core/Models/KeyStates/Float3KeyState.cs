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
    public struct Float3KeyState : IKeyframeState, IVector3State
    {
        // size = 40 bytes, elements size = 38 bytes, padding = 2 bytes
        public const int ByteSize = 40;
        
        public float3 Value; // 12 bytes
        public float Additional; // 4 bytes
        public float3 Value2; // 12 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public VectorType Type; // 1 byte
        
        public Float3KeyState(Vector3Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Float3KeyState(IVector3 value, int frame, float time, EaseType ease)
        {
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.GetModelType();

            switch (Type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector3Value)value;
                    Value = vectorValue.ToFloat3();
                    Value2 = new float3();
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector3Rect)value;
                    Value = vectorRandomRect.MinToFloat3();
                    Value2 = vectorRandomRect.MaxToFloat3();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector3RectStep)value;
                    Value = vectorRandomRectStep.MinToFloat3();
                    Value2 = vectorRandomRectStep.MaxToFloat3();
                    Additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector3Circle)value;
                    Value = vectorRandomCircle.CenterToFloat3();
                    Value2 = new float3();
                    Additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Float3KeyState(Vector3State value, int frame, float time, EaseType ease)
        {
            Value = value.value;
            Value2 = value.value2;
            Additional = value.additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.type;
        }
        public Float3KeyState(Vector3State value)
        {
            Value = value.value;
            Value2 = value.value2;
            Additional = value.additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.type;
        }
        
        public Float3KeyState(float3 value, int frame, float time, EaseType ease)
        {
            Value = value;
            Value2 = new float3();
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.Value;
        }
        public Float3KeyState(float3 value)
        {
            Value = value;
            Value2 = new float3();
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.Value;
        }
        
        public Float3KeyState(float3 min, float3 max, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRect;
        }
        public Float3KeyState(float3 min, float3 max)
        {
            Value = min;
            Value2 = max;
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRect;
        }
        
        public Float3KeyState(float3 min, float3 max, float step, int frame, float time, EaseType ease)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomRectStep;
        }
        public Float3KeyState(float3 min, float3 max, float step)
        {
            Value = min;
            Value2 = max;
            Additional = step;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.RandomRectStep;
        }
        
        public Float3KeyState(float3 center, float radius, int frame, float time, EaseType ease)
        {
            Value = center;
            Value2 = new float3();
            Additional = radius;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = VectorType.RandomCircle;
        }
        public Float3KeyState(float3 center, float radius)
        {
            Value = center;
            Value2 = new float3();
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
        VectorType IVector3State.GetType() => Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float3 IVector3State.GetValue() => Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float3 IVector3State.GetValue2() => Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector3State.GetAdditional() => Additional;
    }
}