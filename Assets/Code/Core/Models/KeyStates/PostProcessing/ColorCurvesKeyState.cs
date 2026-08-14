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
    public struct ColorCurvesKeyState : IKeyframeState, IColorCurvesState, IPostProcessingActiveState
    {
        public float hueVsHue;
        public float satVsSat;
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

            hueVsHue = colorCurvesKey.HueVsHue;
            satVsSat = colorCurvesKey.SatVsSat;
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
        public float GetHueVsHue() => hueVsHue;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetSatVsSat() => satVsSat;
    }
}
