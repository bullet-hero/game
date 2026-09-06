using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces;
using BH.Core.Models.Interfaces.PostProcessing;
using BH.SDK.Models.Enums;
using BH.SDK.Models.PostProcessing;
using BH.Shared.Utils;

namespace BH.Core.Models.KeyStates.PostProcessing
{
    // THE ONE POST-PROCESSING KEY STATE THAT CARRIES NO VALUES, and that is the whole point of it:
    // a ColorCurves key's payload is eight AnimationCurves, which cannot live in an unmanaged struct
    // inside a NativeSortedList that BuildPostProcessingJob takes as a field. The curves live in
    // LevelState.ColorCurves (Core's ColorCurvesGroup, managed, keyed by this same frame); what
    // stays here is exactly what the blend is computed FROM - which keyframes bracket the playhead,
    // and how far between them it sits.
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
