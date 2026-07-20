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
    public struct AnalogGlitchKeyState : IKeyframeState, IAnalogGlitchState, IPostProcessingActiveState
    {
        // size = 32 bytes, elements size = 26 bytes, padding = 6 bytes
        public const int ByteSize = 32;

        public float scanLineJitter; // 4 bytes
        public float verticalJump; // 4 bytes
        public float horizontalShake; // 4 bytes
        public float colorDrift; // 4 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public AnalogGlitchKeyState(AnalogGlitchKey analogGlitchKey, int framerate)
        {
            frame = analogGlitchKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = analogGlitchKey.Ease;
            active = analogGlitchKey.Active;

            scanLineJitter = analogGlitchKey.ScanLineJitter;
            verticalJump = analogGlitchKey.VerticalJump;
            horizontalShake = analogGlitchKey.HorizontalShake;
            colorDrift = analogGlitchKey.ColorDrift;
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
        public float GetScanLineJitter() => scanLineJitter;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetVerticalJump() => verticalJump;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetHorizontalShake() => horizontalShake;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetColorDrift() => colorDrift;
    }
}
