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
    public struct AnalogGlitchKeyState : IKeyframeState, IAnalogGlitchState, IPostProcessingActiveState
    {
        public float scanLineJitter;
        public float verticalJump;
        public float horizontalShake;
        public float colorDrift;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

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
