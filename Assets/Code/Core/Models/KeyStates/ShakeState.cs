using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Keyframes;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

// ReSharper disable InconsistentNaming

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ShakeState : IKeyframeState
    {
        // size = 24 bytes, elements size = 21 bytes, padding = 3 bytes
        public const int ByteSize = 24;
        
        [FormerlySerializedAs("Intensity")]
        public float2 intensity; // 8 bytes
        [FormerlySerializedAs("Speed")]
        public float speed; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        
        public ShakeState(ShakeKey shakeKey, int framerate)
        {
            frame = shakeKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = shakeKey.Ease;

            speed = shakeKey.Speed;
            intensity = shakeKey.IntensityToFloat2();
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public static ShakeState lerp(ShakeState start, ShakeState end, float t)
        {
            var instance = new ShakeState
            {
                frame = FrameUtils.LerpFrame(start.frame, end.frame, t),
                time = math.lerp(start.time, end.time, t),
                ease = end.ease,
                speed = math.lerp(start.speed, end.speed, t),
                intensity = start.intensity
            };
            return instance;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        int IKeyframeState.GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        float IKeyframeState.GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        EaseType IKeyframeState.GetEase() => ease;
    }
}