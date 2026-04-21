using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Shared.Utils;
using BHSDK.Models.Enum;
using BHSDK.Models.Keyframes;
using Core.Models.Interfaces;
using Core.Models.Values;

namespace Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct FloatKeyState : IKeyframeState
    {
        // size = 24 bytes, elements size = 24 bytes, padding = 0 bytes
        public const int ByteSize = 24;
        
        public FloatState Value; // 16 byte
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly float Default = 0f;
        
        public FloatKeyState(FloatKey value, int framerate)
        {
            Frame = value.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = value.Ease;
            
            Value = new FloatState(value.Value);
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
    }
}