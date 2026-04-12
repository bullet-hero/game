using System.Runtime.CompilerServices;
using BH.Shared.Utils;
using BHSDK.Models.Components;
using BHSDK.Models.Enum;
using Core.Extensions;
using Core.Models.Interfaces;
using Unity.Mathematics;
// ReSharper disable InconsistentNaming

namespace Core.Models.Keyframes
{
    public struct ShakeState : IKeyframeState
    {
        public int Frame;
        public float Time;
        public EaseType Ease;
        
        public float Speed;
        public float2 Intensity;
        
        public static readonly float2 Default = new(0f, 0f);
        public int GetFrame() => Frame;
        public float GetTime() => Time;
        public EaseType GetEase() => Ease;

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
    }
}