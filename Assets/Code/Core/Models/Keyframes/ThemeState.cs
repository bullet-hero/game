using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Events;
using BH.Shared.Utils;

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ThemeState : IKeyframeState
    {
        // size = 16 bytes, elements size = 13 bytes, padding = 3 bytes
        public const int ByteSize = 16;

        public int ThemeIndex; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly int Default = 0;

        public ThemeState(ThemeKeyframe theme, int framerate)
        {
            Frame = theme.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = theme.Ease;
            
            ThemeIndex = theme.ThemeIndex;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
    }
}