using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct LensDistortionState : ILensDistortionState
    {
        public Vector2State multiplier;
        public Vector2State center;
        public float intensity;
        public float scale;

        public LensDistortionState(Vector2State multiplier, Vector2State center, float intensity, float scale)
        {
            this.multiplier = multiplier;
            this.center = center;
            this.intensity = intensity;
            this.scale = scale;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetMultiplier() => multiplier;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScale() => scale;
    }
}
