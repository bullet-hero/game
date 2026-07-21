using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enum;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct LiftGammaGainKeyState : IKeyframeState, ILiftGammaGainState, IPostProcessingActiveState
    {
        // size = 160 bytes, elements size = 157 bytes, padding = 3 bytes
        public const int ByteSize = 160;

        public Color4State liftColor; // 48 bytes
        public Color4State gammaColor; // 48 bytes
        public Color4State gainColor; // 48 bytes
        public int frame; // 4 bytes
        public float time; // 4 bytes
        public bool lift; // 1 byte
        public bool gamma; // 1 byte
        public bool gain; // 1 byte
        public EaseType ease; // 1 byte
        public bool active; // 1 byte

        public LiftGammaGainKeyState(LiftGammaGainKey liftGammaGainKey, int framerate)
        {
            frame = liftGammaGainKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = liftGammaGainKey.Ease;
            active = liftGammaGainKey.Active;

            lift = liftGammaGainKey.Lift;
            liftColor = new Color4State(liftGammaGainKey.LiftColor4);
            gamma = liftGammaGainKey.Gamma;
            gammaColor = new Color4State(liftGammaGainKey.GammaColor4);
            gain = liftGammaGainKey.Gain;
            gainColor = new Color4State(liftGammaGainKey.GainColor4);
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
        public bool GetLift() => lift;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetLiftColor() => liftColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGamma() => gamma;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetGammaColor() => gammaColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGain() => gain;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetGainColor() => gainColor;
    }
}
