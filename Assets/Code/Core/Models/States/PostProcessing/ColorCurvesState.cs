using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct ColorCurvesState : IColorCurvesState
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;

        public float hueVsHue; // 4 bytes
        public float satVsSat; // 4 bytes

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
