using System;
using System.Runtime.CompilerServices;
using BH.Core.Models.Interfaces.PostProcessing;

namespace BH.Core.Models.States.PostProcessing
{
    [Serializable]
    public struct BloomState : IBloomState
    {
        public Color4State color;
        public float intensity;
        public float scatter;

        public BloomState(Color4State color, float intensity, float scatter)
        {
            this.color = color;
            this.intensity = intensity;
            this.scatter = scatter;
        }

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public Color4State GetColor() => color;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetIntensity() => intensity;

        [MethodImpl(MethodImplOptions.AggressiveInlining)]
        public float GetScatter() => scatter;
    }
}
