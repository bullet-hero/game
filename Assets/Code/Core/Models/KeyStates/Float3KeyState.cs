using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Enums.Values;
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
    public struct Float3KeyState : IKeyframeState, IVector3State
    {
        [FormerlySerializedAs("Value1")]
        public float3 value1;
        [FormerlySerializedAs("Additional")]
        public float additional;
        [FormerlySerializedAs("Value2")]
        public float3 value2;
        [FormerlySerializedAs("Frame")]
        public int frame;
        [FormerlySerializedAs("Time")]
        public float time;
        [FormerlySerializedAs("Ease")]
        public EaseType ease;
        [FormerlySerializedAs("Type")]
        public VectorType type;
        
        public Float3KeyState(Vector3Key value, int framerate)
            : this(value.Value, value.Frame, FrameUtils.ToTime(value.Frame, framerate), value.Ease) { }
        
        public Float3KeyState(IVector3 value, int frame, float time, EaseType ease)
        {
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.GetModelType();

            switch (type)
            {
                case VectorType.Value:
                    var vectorValue = (Vector3Value)value;
                    value1 = vectorValue.ToFloat3();
                    value2 = new float3();
                    additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var vectorRandomRect = (Vector3Rect)value;
                    value1 = vectorRandomRect.MinToFloat3();
                    value2 = vectorRandomRect.MaxToFloat3();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var vectorRandomRectStep = (Vector3RectStep)value;
                    value1 = vectorRandomRectStep.MinToFloat3();
                    value2 = vectorRandomRectStep.MaxToFloat3();
                    additional = vectorRandomRectStep.Step;
                    break;
                case VectorType.RandomRectUniform:
                    var vectorRandomRectUniform = (Vector3RectUniform)value;
                    value1 = vectorRandomRectUniform.MinToFloat3();
                    value2 = vectorRandomRectUniform.MaxToFloat3();
                    additional = 0f;
                    break;
                case VectorType.RandomRectStepUniform:
                    var vectorRandomRectStepUniform = (Vector3RectStepUniform)value;
                    value1 = vectorRandomRectStepUniform.MinToFloat3();
                    value2 = vectorRandomRectStepUniform.MaxToFloat3();
                    additional = vectorRandomRectStepUniform.Step;
                    break;
                case VectorType.RandomCircle:
                    var vectorRandomCircle = (Vector3Circle)value;
                    value1 = vectorRandomCircle.CenterToFloat3();
                    value2 = new float3();
                    additional = vectorRandomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        
        public Float3KeyState(Vector3State value, int frame, float time, EaseType ease)
        {
            value1 = value.value;
            value2 = value.value2;
            additional = value.additional;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = value.type;
        }
        public Float3KeyState(Vector3State value)
        {
            value1 = value.value;
            value2 = value.value2;
            additional = value.additional;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = value.type;
        }
        
        public Float3KeyState(float3 value1, int frame, float time, EaseType ease)
        {
            this.value1 = value1;
            value2 = new float3();
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.Value;
        }
        public Float3KeyState(float3 value1)
        {
            this.value1 = value1;
            value2 = new float3();
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.Value;
        }
        
        public Float3KeyState(float3 min, float3 max, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomRect;
        }
        public Float3KeyState(float3 min, float3 max)
        {
            value1 = min;
            value2 = max;
            additional = 0f;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomRect;
        }
        
        public Float3KeyState(float3 min, float3 max, float step, int frame, float time, EaseType ease)
        {
            value1 = min;
            value2 = max;
            additional = step;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomRectStep;
        }
        public Float3KeyState(float3 min, float3 max, float step)
        {
            value1 = min;
            value2 = max;
            additional = step;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomRectStep;
        }
        
        public Float3KeyState(float3 center, float radius, int frame, float time, EaseType ease)
        {
            value1 = center;
            value2 = new float3();
            additional = radius;
            this.frame = frame;
            this.time = time;
            this.ease = ease;
            type = VectorType.RandomCircle;
        }
        public Float3KeyState(float3 center, float radius)
        {
            value1 = center;
            value2 = new float3();
            additional = radius;
            frame = FrameRules.MinFrame;
            time = FrameRules.MinTime;
            ease = FrameRules.DefaultEase;
            type = VectorType.RandomCircle;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public VectorType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float3 GetValue2() => value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetAdditional() => additional;
    }
}