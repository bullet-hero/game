using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.SDK.Models.Enum;
using BH.SDK.Models.Enum.Values;
using BH.SDK.Models.Keyframes;
using BH.SDK.Models.Values;
using BH.Shared.Utils;
using UnityEngine.Serialization;

namespace BH.Core.Models.KeyStates
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ScreenLimitKeyState : IKeyframeState, IScreenLimitState
    {
        // size = 20 bytes, elements size = 18 bytes, padding = 2 bytes
        public const int ByteSize = 20;

        [FormerlySerializedAs("Value1")]
        public float value1; // 4 bytes
        [FormerlySerializedAs("Value2")]
        public float value2; // 4 bytes
        [FormerlySerializedAs("Frame")]
        public int frame; // 4 bytes
        [FormerlySerializedAs("Time")]
        public float time; // 4 bytes
        [FormerlySerializedAs("Ease")]
        public EaseType ease; // 1 byte
        [FormerlySerializedAs("Type")]
        public ScreenLimitType type; // 1 byte

        public bool HasLimit => type != ScreenLimitType.None;

        // Same value1/value2/type resolution as ScreenLimitState(IScreenLimit) - this is that
        // struct's keyframed counterpart, just with frame/time/ease on top (see ThemeState for the
        // same "wrap a per-frame reference + tagged value" shape).
        public ScreenLimitKeyState(ScreenLimitKey key, int framerate)
        {
            frame = key.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = key.Ease;

            type = key.ScreenLimit.GetModelType();
            switch (type)
            {
                case ScreenLimitType.None:
                    value1 = 0f;
                    value2 = 0f;
                    break;
                case ScreenLimitType.Fixed:
                    var fixedLimit = (ScreenLimitFixed)key.ScreenLimit;
                    value1 = fixedLimit.Aspect.GetAspect();
                    value2 = 0f;
                    break;
                case ScreenLimitType.Bounds:
                    var boundsLimit = (ScreenLimitBounds)key.ScreenLimit;
                    value1 = boundsLimit.MinAspect.GetAspect();
                    value2 = boundsLimit.MaxAspect.GetAspect();
                    break;
                default:
                    throw new ArgumentOutOfRangeException();
            }
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        
        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public ScreenLimitType GetStateType() => type;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetValue1() => value1;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetValue2() => value2;
    }
}
