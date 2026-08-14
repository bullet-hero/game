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
    public struct ChromaticAberrationKeyState : IKeyframeState, IChromaticAberrationState, IPostProcessingActiveState
    {
        public float intensity;
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public ChromaticAberrationKeyState(ChromaticAberrationKey chromaticAberrationKey, int framerate)
        {
            frame = chromaticAberrationKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = chromaticAberrationKey.Ease;
            active = chromaticAberrationKey.Active;

            intensity = chromaticAberrationKey.Intensity;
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
