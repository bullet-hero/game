using System;
using System.Runtime.CompilerServices;
using System.Runtime.InteropServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    [StructLayout(LayoutKind.Sequential, Size = ByteSize)]
    public struct WhiteBalanceState : IWhiteBalanceState
    {
        // size = 8 bytes, elements size = 8 bytes, padding = 0 bytes
        public const int ByteSize = 8;

        public float temperature; // 4 bytes
        public float tint; // 4 bytes

        public WhiteBalanceState(float temperature, float tint)
        {
            this.temperature = temperature;
            this.tint = tint;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTemperature() => temperature;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetTint() => tint;
    }
}
