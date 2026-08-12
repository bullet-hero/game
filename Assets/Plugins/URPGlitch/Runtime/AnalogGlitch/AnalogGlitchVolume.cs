using System;
using UnityEngine.Rendering;

namespace URPGlitch
{
    [Serializable]
    [VolumeComponentMenu("Analog Glitch")]
    public class AnalogGlitchVolume : VolumeComponent
    {
        public ClampedFloatParameter scanLineJitter = new(0f, 0f, 1f);
        public ClampedFloatParameter verticalJump = new(0f, 0f, 1f);
        public ClampedFloatParameter horizontalShake = new(0f, 0f, 1f);
        public ClampedFloatParameter colorDrift = new(0f, 0f, 1f);

        /// <summary> True when at least one channel would actually change a pixel. Mirrors
        /// DigitalGlitchVolume.IsActive; the feature and the pass both gate on it, so a fully
        /// zeroed analog glitch costs no render pass at all. </summary>
        public bool IsActive =>
            scanLineJitter.value > 0f || verticalJump.value > 0f ||
            horizontalShake.value > 0f || colorDrift.value > 0f;
    }
}

