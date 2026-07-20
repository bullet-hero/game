using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enum;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct WhiteBalanceKeyState : IKeyframeState, IWhiteBalanceState, IPostProcessingActiveState
    {
        // size = 24 bytes, elements size = 18 bytes, padding = 6 bytes
        public const int ByteSize = 24;

        public float temperature; // 4 bytes
        public float tint; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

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
