using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct WhiteBalanceKeyState : IKeyframeState, IWhiteBalanceState, IPostProcessingActiveState
    {
        public float temperature;
        public float tint;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public WhiteBalanceKeyState(WhiteBalanceKey whiteBalanceKey, int framerate)
        {
            frame = whiteBalanceKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = whiteBalanceKey.Ease;
            active = whiteBalanceKey.Active;

            temperature = whiteBalanceKey.Temperature;
            tint = whiteBalanceKey.Tint;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetActive() => active;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTemperature() => temperature;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTint() => tint;
    }
}
