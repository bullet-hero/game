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
    public struct DigitalGlitchKeyState : IKeyframeState, IDigitalGlitchState, IPostProcessingActiveState
    {
        public float intensity;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public DigitalGlitchKeyState(DigitalGlitchKey digitalGlitchKey, int framerate)
        {
            frame = digitalGlitchKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = digitalGlitchKey.Ease;
            active = digitalGlitchKey.Active;

            intensity = digitalGlitchKey.Intensity;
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
        public float GetIntensity() => intensity;
    }
}
