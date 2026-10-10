using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    // Carries no values: eight AnimationCurves cannot live in an unmanaged struct in a NativeSortedList. They
    // live in LevelState.ColorCurves keyed by this frame; this holds what the blend is computed FROM.
    [Serializable]
    public struct ColorCurvesKeyState : IKeyframeState, IPostProcessingActiveState
    {
        public int frame;
        public float time;
        public EaseType ease;
        public bool active;

        public ColorCurvesKeyState(ColorCurvesKey colorCurvesKey, int framerate)
        {
            frame = colorCurvesKey.Frame;
            time = FrameUtils.ToTime(frame, framerate);
            ease = colorCurvesKey.Ease;
            active = colorCurvesKey.Active;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public int GetFrame() => frame;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTime() => time;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public EaseType GetEase() => ease;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetActive() => active;
    }
}
