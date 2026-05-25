using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Values;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.Shared.Utils;

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ZoomState : IKeyframeState, IFloatState
    {
        // size = 32 bytes, elements size = 25 bytes, padding = 7 bytes
        public const int ByteSize = 32;
        
        public FloatState Value; // 16 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly float Default = 1f;

        public ZoomState(Zoom zoom, int framerate)
        {
            Frame = zoom.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = zoom.Ease;
            
            Value = new FloatState(zoom.Size);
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