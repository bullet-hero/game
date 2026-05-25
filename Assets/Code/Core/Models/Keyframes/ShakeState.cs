using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Keyframes;
using BH.Shared.Utils;
using Unity.Mathematics;

// ReSharper disable InconsistentNaming

namespace BH.Core.Models.Keyframes
{
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ShakeState : IKeyframeState
    {
        // size = 32 bytes, elements size = 21 bytes, padding = 11 bytes
        public const int ByteSize = 32;
        
        public float2 Intensity; // 8 bytes
        public float Speed; // 4 bytes
        public int Frame; // 4 bytes
        public float Time; // 4 bytes
        public EaseType Ease; // 1 byte
        
        public static readonly float2 Default = new(0f, 0f);

        public ShakeState(Shake shake, int framerate)
        {
            Frame = shake.Frame;
            Time = FrameUtils.ToTime(Frame, framerate);
            Ease = shake.Ease;

            Speed = shake.Speed;
            Intensity = shake.IntensityToFloat2();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ShakeState lerp(ShakeState start, ShakeState end, float t)
        {
            var instance = new ShakeState
            {
                Frame = FrameUtils.LerpFrame(start.Frame, end.Frame, t),
                Time = math.lerp(start.Time, end.Time, t),
                Ease = end.Ease,
                Speed = math.lerp(start.Speed, end.Speed, t),
                Intensity = start.Intensity
            };
            return instance;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => Frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => Time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => Ease;
    }
}