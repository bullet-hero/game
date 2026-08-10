using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct VignetteState : IVignetteState
    {
        public Color4State color;
        public Vector2State center;
        public float intensity;
        public float smoothness;
        public bool rounded;

        public VignetteState(Color4State color, Vector2State center, float intensity, float smoothness, bool rounded)
        {
            this.color = color;
            this.center = center;
            this.intensity = intensity;
            this.smoothness = smoothness;
            this.rounded = rounded;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetColor() => color;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Vector2State GetCenter() => center;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetSmoothness() => smoothness;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public bool GetRounded() => rounded;
    }
}
