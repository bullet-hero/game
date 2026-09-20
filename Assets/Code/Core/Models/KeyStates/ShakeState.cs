using System;
using System.Runtime.CompilerServices;
using BH.Core.Extensions;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enums;
using BH.SDK.Models.Keyframes;
using BH.Shared.Utils;
using Unity.Mathematics;
using UnityEngine.Serialization;

// ReSharper disable InconsistentNaming

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    public struct ShakeState : IKeyframeState
    {
        [FormerlySerializedAs("Intensity")]
        public float2 intensity;
        [FormerlySerializedAs("Speed")]
        public float speed;
        [FormerlySerializedAs("Frame")]
        public int frame;
        [FormerlySerializedAs("Time")]
        public float time;
        [FormerlySerializedAs("Ease")]
        public EaseType ease;
        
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
                intensity = math.lerp(start.intensity, end.intensity, t)
            };
            return instance;
        }
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;
        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;
    }
}