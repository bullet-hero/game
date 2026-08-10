using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct WhiteBalanceState : IWhiteBalanceState
    {
        public float temperature;
        public float tint;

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
