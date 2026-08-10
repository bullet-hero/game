using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct ColorCurvesState : IColorCurvesState
    {
        public float hueVsHue;
        public float satVsSat;

        public ColorCurvesState(float hueVsHue, float satVsSat)
        {
            this.hueVsHue = hueVsHue;
            this.satVsSat = satVsSat;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetHueVsHue() => hueVsHue;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetSatVsSat() => satVsSat;
    }
}
