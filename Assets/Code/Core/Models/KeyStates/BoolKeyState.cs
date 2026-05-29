using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Keyframes;
using BH.SDK.Rules;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct BoolKeyState : IKeyframeState
    {
        // size = 16 bytes, elements size = 9 bytes, padding = 7 bytes
        public const int ByteSize = 16;
        
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public bool Value; // 1 byte
        
        public BoolKeyState(BoolKey boolKey, int framerate)
        {
            Frame = boolKey.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Value = boolKey.Value;
        }
        
        public BoolKeyState(bool value, int frame, float time)
        {
            Value = value;
            Frame = frame;
            Time = time;
        }
        public BoolKeyState(bool value)
        {
            Value = value;
            Frame = FrameRules.MinFrame;
            Time = FrameRules.MinTime;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => EaseType.Constant;
    }
}