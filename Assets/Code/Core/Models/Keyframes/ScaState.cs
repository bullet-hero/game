using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Values;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ScaState : IKeyframeState, IVector2State
    {
        // size = 32 bytes, elements size = 30 bytes, padding = 2 bytes
        public const int ByteSize = 32;
        
        // Why not use Vector2State? Because it has padding, only this way I can make Sca size is 32 bytes
        
        public float2 Value; // 8 bytes
        public float2 Value2; // 8 bytes
        public float Additional; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        public VectorType Type; // 1 byte
        
        public static readonly float2 Default = new(1f, 1f);

        public ScaState(Sca sca, int framerate)
        {
            Frame = sca.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = sca.Ease;
            Type = sca.Vector2.GetModelType();

            switch (Type)
            {
                case VectorType.Value:
                    var value = (Vector2Value)sca.Vector2;
                    Value = value.ToFloat2();
                    Value2 = math.float2(0f);
                    Additional = 0f;
                    break;
                case VectorType.RandomRect:
                    var randomRect = (Vector2Rect)sca.Vector2;
                    Value = randomRect.MinToFloat2();
                    Value2 = randomRect.MaxToFloat2();
                    Additional = 0f;
                    break;
                case VectorType.RandomRectStep:
                    var randomRectStep = (Vector2RectStep)sca.Vector2;
                    Value = randomRectStep.MinToFloat2();
                    Value2 = randomRectStep.MaxToFloat2();
                    Additional = randomRectStep.Step;
                    break;
                case VectorType.RandomCircle:
                    var randomCircle = (Vector2Circle)sca.Vector2;
                    Value = randomCircle.CenterToFloat2();
                    Value2 = math.float2(0f);
                    Additional = randomCircle.Radius;
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }
        public ScaState(Vector2State value, int frame, float time, EaseType ease)
        {
            Value = value.Value;
            Value2 = value.Value2;
            Additional = value.Additional;
            Frame = frame;
            Time = time;
            Ease = ease;
            Type = value.Type;
        }
        public ScaState(Vector2State value)
        {
            Value = value.Value;
            Value2 = value.Value2;
            Additional = value.Additional;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = value.Type;
        }
        public ScaState(float2 value)
        {
            Value = value;
            Value2 = new float2();
            Additional = 0f;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
            Type = VectorType.Value;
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