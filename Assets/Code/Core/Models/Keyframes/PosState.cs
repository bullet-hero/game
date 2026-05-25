using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Values;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;
using Unity.Mathematics;

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct PosState : IKeyframeState, IVector2State
    {
        // size = 64 bytes, elements size = 57 bytes, padding = 7 bytes
        public const int ByteSize = 64;
        
        public Vector2State Value; // 24 bytes
        public AlignmentState Anchor; // 24 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly float2 Default = new(0f, 0f);
        
        public PosState(Pos pos, int framerate)
        {
            Frame = pos.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = pos.Ease;
            
            Value = new Vector2State(pos.Vector2);
            Anchor = new AlignmentState(pos.Anchor);
        }
        public PosState(Vector2State value, AlignmentState anchor, int frame, float time, EaseType ease)
        {
            Value = value;
            Anchor = anchor;
            Frame = frame;
            Time = time;
            Ease = ease;
        }
        public PosState(Vector2State value, AlignmentState anchor)
        {
            Value = value;
            Anchor = anchor;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
        }
        public PosState(Vector2State value)
        {
            Value = value;
            Anchor = AlignmentState.MiddleCenterState;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
        }
        public PosState(float2 value, AlignmentState anchor)
        {
            Value = new Vector2State(value);
            Anchor = anchor;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
            Ease = FrameRules.DefaultEase;
        }
        public PosState(float2 value)
        {
            Value = new Vector2State(value);
            Anchor = AlignmentState.MiddleCenterState;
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
        VectorType IVector2State.GetType() => Value.Type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue() => Value.Value;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float2 IVector2State.GetValue2() => Value.Value2;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IVector2State.GetAdditional() => Value.Additional;
    }
}