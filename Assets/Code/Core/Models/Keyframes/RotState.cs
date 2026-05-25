using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Core.Models.Interfaces;
using Core.Models.Values;

namespace Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct RotState : IKeyframeState, IFloatState
    {
        // size = 32 bytes, elements size = 25 bytes, padding = 7 bytes
        public const int ByteSize = 32;
        
        public FloatState Value; // 16 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly float Default = 0f;
        
        public RotState(Rot rot, int framerate)
        {
            Frame = rot.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = rot.Ease;
            
            Value = new FloatState(rot.Angle);
        }
        public RotState(FloatState value, int frame, float time, EaseType ease)
        {
            Value = value;
            Frame = frame;
            Time = time;
            Ease = ease;
        }
        public RotState(FloatState value)
        {
            Value = value;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
        }
        public RotState(float value)
        {
            Value = new FloatState(value);
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
        
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        FloatType IFloatState.GetType() => Value.Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue() => Value.Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetValue2() => Value.Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IFloatState.GetAdditional() => Value.Additional;
    }
}