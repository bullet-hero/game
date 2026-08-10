using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct ChromaticAberrationState : IChromaticAberrationState
    {
        public float intensity;

        public ChromaticAberrationState(float intensity)
        {
            this.intensity = intensity;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;
    }
}
