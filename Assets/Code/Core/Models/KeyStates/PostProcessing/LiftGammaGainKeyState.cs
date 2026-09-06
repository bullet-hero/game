using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.Core.Models.States;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    [Serializable]
    public struct LiftGammaGainKeyState : IKeyframeState, ILiftGammaGainState, IPostProcessingActiveState
    {
        public Color3State liftColor;
        public Color3State gammaColor;
        public Color3State gainColor;
        public int frame;
        public float time;
        public bool lift;
        public bool gamma;
        public bool gain;
        public EaseType ease;
        public bool active;

        public LiftGammaGainKeyState(LiftGammaGainKey liftGammaGainKey, int framerate)
        {
            frame = liftGammaGainKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = liftGammaGainKey.Ease;
            active = liftGammaGainKey.Active;

            lift = liftGammaGainKey.Lift;
            liftColor = new Color3State(liftGammaGainKey.LiftColor3);
            gamma = liftGammaGainKey.Gamma;
            gammaColor = new Color3State(liftGammaGainKey.GammaColor3);
            gain = liftGammaGainKey.Gain;
            gainColor = new Color3State(liftGammaGainKey.GainColor3);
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
        public Color3State GetLiftColor() => liftColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGamma() => gamma;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetGammaColor() => gammaColor;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetGain() => gain;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color3State GetGainColor() => gainColor;
    }
}
